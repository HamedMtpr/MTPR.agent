using MTPR.Agent.Core.Abstractions.Agents;
using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Abstractions.Coding;
using MTPR.Agent.Core.Builders;
using MTPR.Agent.Core.Exceptions;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Models.Agents;
using MTPR.Agent.Core.Models.Coding;
using MTPR.Agent.Core.Options;
using MTPR.Agent.Core.Parsers;

namespace MTPR.Agent.Core.Runners;

/// <summary>
/// Runs the agent loop: the language model reasons, requests tools, observes their results,
/// and reasons again until it gives a final answer or a limit is reached.
/// When a context builder is given, its context for the task is appended to the instructions of every run.
/// When a run journal is given, it receives the outcome of every run.
/// When a checkpointer is given, it saves the state of the task after every iteration and at the end of the run.
/// When a monitor is given, the outcome of a run carries the report of what the runner used.
/// A run always ends with an outcome: a failure inside the loop ends it as failed, and a limit that is used up ends it as stopped by the limit.
/// </summary>
public sealed class AgentRunner(
    ILanguageModel languageModel,
    IToolRegistry registry,
    IToolExecutor executor,
    IToolCallParser parser,
    ISystemPromptBuilder promptBuilder,
    IToolResultFormatter formatter,
    IAgentLogger logger,
    AgentOptions options,
    ICompletionCriteria completionCriteria,
    CodingSession session,
    IContextBuilder? contextBuilder = null,
    IRunJournal? runJournal = null,
    IRunCheckpointer? checkpointer = null,
    IRunMonitor? monitor = null) : IAgentRunner
{
    private const int maxRefusedCallCharacters = 300;

    // A model that gives a final answer too early has often lost the way in which the work goes on, not the will to do it.
    private const string completionReminder =
        "Call the tools that this needs, each in a fenced block named tool_call as the instructions describe, and give the final answer after them.";

    /// <inheritdoc />
    public async Task<AgentResult> RunAsync(IAgentTask task, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(task);

        session.SetTaskRequirements(task.Description);
        logger.Log(new(AgentEventKind.RunStarted, 0, task.Description));

        var state = new AgentExecutionState(new Conversation(await buildInstructionsAsync(task, cancellationToken)));

        state.Conversation.AddUserMessage(task.Description);

        var result = report(state, await runLoopAsync(state, task, cancellationToken));

        log(state, AgentEventKind.RunCompleted, $"{result.Status}: {result.Summary}");
        await checkpointAsync(state, task, result);
        await recordAsync(state, task, result);

        return result;
    }

    private AgentResult report(AgentExecutionState state, AgentResult result)
    {
        if (monitor is null)
        {
            return result;
        }

        var usage = monitor.Complete(result);

        log(state, AgentEventKind.UsageReported, usage.Describe());

        return result with { Report = usage };
    }

    private Task checkpointAsync(AgentExecutionState state, IAgentTask task, AgentResult? result) =>
        checkpointer is null
            ? Task.CompletedTask
            : RunCheckpoint.SaveAsync(checkpointer, logger, task, result, state.Iteration);

    private async Task recordAsync(AgentExecutionState state, IAgentTask task, AgentResult result)
    {
        if (runJournal is null)
        {
            return;
        }

        try
        {
            // A cancelled run is recorded as well, so the token of the run is not used here.
            await runJournal.RecordAsync(task, result, CancellationToken.None);
            log(state, AgentEventKind.MemoryStored, "The outcome of the run was stored in memory.");
        }
        catch (Exception exception)
        {
            // The run is over; a memory that cannot be written must not change its outcome.
            log(state, AgentEventKind.KnowledgeFailed, $"The outcome of the run could not be stored in memory: {exception.Message}");
        }
    }

    private async Task<string> buildInstructionsAsync(IAgentTask task, CancellationToken cancellationToken)
    {
        var instructions = promptBuilder.Build(registry.Definitions);

        if (contextBuilder is null)
        {
            return instructions;
        }

        try
        {
            var context = await contextBuilder.BuildAsync(task, cancellationToken);

            return context.Length == 0
                ? instructions
                : $"{instructions}{Environment.NewLine}{Environment.NewLine}{context}";
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // The loop reports the cancellation as the outcome of the run.
            return instructions;
        }
    }

    private async Task<AgentResult> runLoopAsync(AgentExecutionState state, IAgentTask task, CancellationToken cancellationToken)
    {
        try
        {
            while (state.Iteration < options.MaxIterations)
            {
                cancellationToken.ThrowIfCancellationRequested();
                state.BeginIteration();

                var result = await runIterationAsync(state, cancellationToken);

                if (result is not null)
                {
                    return result;
                }

                await checkpointAsync(state, task, null);
            }

            return finish(
                state,
                AgentStatus.IterationLimitReached,
                $"Stopped after {state.Iteration} iterations without completing the task.");
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return finish(state, AgentStatus.Cancelled, "The run was cancelled.");
        }
        catch (ResourceLimitException exception)
        {
            log(state, AgentEventKind.LimitReached, exception.Message);

            return finish(state, AgentStatus.ResourceLimitReached, exception.Message);
        }
        catch (Exception exception)
        {
            // Whatever went wrong, the run ends with an outcome, so that the state of the task is saved and the task can be continued.
            return finish(state, AgentStatus.Failed, $"The run stopped because of an unexpected error: {exception.Message}");
        }
    }

    private async Task<AgentResult?> runIterationAsync(AgentExecutionState state, CancellationToken cancellationToken)
    {
        compact(state);

        var request = state.Conversation.CreateRequest(
            options.Model,
            options.Temperature,
            options.MaxOutputTokens);

        log(state, AgentEventKind.ModelRequested, $"{request.Messages.Count} messages");

        LanguageModelResponse response;

        try
        {
            response = await languageModel.CompleteAsync(request, cancellationToken);
        }
        catch (Exception exception) when (exception is not ResourceLimitException && !cancellationToken.IsCancellationRequested)
        {
            // A provider fails in more ways than it announces: the answer does not arrive in time, the connection breaks, or the answer cannot be read.
            var reason = exception is OperationCanceledException ? "The call did not finish in time." : exception.Message;

            return finish(state, AgentStatus.Failed, $"Language model call failed: {reason}");
        }

        state.RecordUsage(response.Usage);
        log(state, AgentEventKind.ModelResponded, $"Finish reason: {response.FinishReason}");

        if (string.IsNullOrWhiteSpace(response.Content))
        {
            return finish(state, AgentStatus.Failed, "The language model returned an empty response.");
        }

        if (response.FinishReason == FinishReason.ContentFilter)
        {
            return finish(state, AgentStatus.Failed, "The response was withheld by the content filter.");
        }

        state.Conversation.AddAssistantMessage(response.Content);

        var parsed = parser.Parse(response.Content, $"call-{state.Iteration}");

        if (!parsed.IsFinalAnswer)
        {
            return await observeAsync(state, parsed, cancellationToken);
        }

        if (response.FinishReason == FinishReason.Length)
        {
            return finish(state, AgentStatus.Failed, "The response was cut off by the token limit.");
        }

        // A model that knows another tool protocol sometimes writes its calls in that form. Such a reply is no final answer:
        // taken for one, it would be refused for what the task still lacks, or accepted with markup as its answer.
        // The model is told that nothing was executed, as it is for a tool call that cannot be read.
        return ToolCallAttempt.Describe(parsed.Text, registry.Definitions.Select(definition => definition.Name)) is { } unreadable
            ? await observeAsync(state, new(parsed.Text, [], [unreadable]), cancellationToken)
            : await acceptFinalAnswerAsync(state, parsed.Text, cancellationToken);
    }

    private async Task<AgentResult?> observeAsync(
        AgentExecutionState state,
        ToolCallParseResult parsed,
        CancellationToken cancellationToken)
    {
        foreach (var error in parsed.Errors)
        {
            log(state, AgentEventKind.Warning, error);
        }

        var results = new List<ToolResult>();

        foreach (var call in parsed.Calls)
        {
            results.Add(await executeAsync(state, call, cancellationToken));
        }

        state.RecordIterationOutcome(results.Any(result => result.Status == ToolStatus.Succeeded));
        state.Conversation.AddUserMessage(formatter.Format(results, parsed.Errors));

        return state.ConsecutiveFailures >= options.MaxConsecutiveFailures
            ? finish(
                state,
                AgentStatus.Failed,
                $"Stopped after {state.ConsecutiveFailures} consecutive iterations without a successful tool call.")
            : null;
    }

    private async Task<AgentResult?> acceptFinalAnswerAsync(
        AgentExecutionState state,
        string answer,
        CancellationToken cancellationToken)
    {
        var unmet = await completionCriteria.GetUnmetAsync(session, cancellationToken);

        if (unmet.Count == 0)
        {
            return finish(state, AgentStatus.Succeeded, answer);
        }

        var message = "The task is not complete yet. Fix the following before the final answer:"
            + Environment.NewLine
            + string.Join(Environment.NewLine, unmet.Select(item => $"- {item}"))
            + Environment.NewLine
            + completionReminder;

        log(state, AgentEventKind.Warning, message);
        state.Conversation.AddUserMessage(message);

        // An answer that is not accepted is an iteration without progress, as one in which no tool call succeeded. A model that answers
        // the same again and again cannot go on, and the run ends instead of repeating its refusal up to the iteration limit.
        state.RecordIterationOutcome(false);

        return state.ConsecutiveFailures >= options.MaxConsecutiveFailures
            ? finish(
                state,
                AgentStatus.Failed,
                $"Stopped after {state.ConsecutiveFailures} consecutive iterations without a successful tool call. The task is not complete: {string.Join(' ', unmet)}")
            : null;
    }

    private async Task<ToolResult> executeAsync(
        AgentExecutionState state,
        ToolCall call,
        CancellationToken cancellationToken)
    {
        log(state, AgentEventKind.ToolStarted, $"{call.Name} ({call.Id})");

        var result = await executor.ExecuteAsync(call, cancellationToken);

        state.RecordToolCall();
        log(state, AgentEventKind.ToolCompleted, $"{call.Name} ({call.Id}): {result.Status}");

        if (result.Status == ToolStatus.Denied)
        {
            // The independent reviewer reads the task and the changes, not this conversation. It has to learn what the agent was not
            // allowed to do, or it reports the part of the task that is missing for that reason as a defect of the changes.
            session.RecordRefusedCall(new(call.Name, describe(call.Arguments.GetRawText()), describe(result.Content)));
        }

        return result;
    }

    private static string describe(string text) =>
        ContextText.Shorten(ContextText.SingleLine(text), maxRefusedCallCharacters);

    // A long run would otherwise send an ever larger conversation, until the model cannot take it any more.
    private void compact(AgentExecutionState state)
    {
        if (options.MaxConversationCharacters is not { } limit)
        {
            return;
        }

        var shortened = ConversationCompactor.Compact(state.Conversation, limit);

        if (shortened > 0)
        {
            log(
                state,
                AgentEventKind.ConversationCompacted,
                $"{shortened} earlier message(s) were shortened to keep the conversation within {limit} characters.");
        }
    }

    private static AgentResult finish(AgentExecutionState state, AgentStatus status, string summary) =>
        new(status, summary, state.Iteration);

    private void log(AgentExecutionState state, AgentEventKind kind, string message) =>
        logger.Log(new(kind, state.Iteration, message));
}
