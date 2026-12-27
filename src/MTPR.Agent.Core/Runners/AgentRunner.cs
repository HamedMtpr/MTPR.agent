using System.Text.Json;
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
/// When a monitor is given, the outcome of a run carries the report of what the runner used, and a run whose audit log lacks an entry fails.
/// When a conversation is given, every run answers one message of it: it starts with what the messages before it left.
/// A run always ends with an outcome: a failure inside the loop ends it as failed, and a limit that is used up ends it as stopped by the limit.
/// The model calls the tools in the text protocol of the agent or in the native form of its provider, as the options say. In the native form
/// the tools go with every request, and the result of every call goes back bound to it; a call whose arguments cannot be read is answered
/// as such, without being executed.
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
    IRunMonitor? monitor = null,
    IRunConversation? conversation = null) : IAgentRunner
{
    private const int maxRefusedCallCharacters = 300;

    // A model that gives a final answer too early has often lost the way in which the work goes on, not the will to do it.
    private const string completionReminder =
        "Call the tools that this needs, each in a fenced block named tool_call as the instructions describe, and give the final answer after them.";

    private const string nativeCompletionReminder =
        "Call the tools that this needs through the tool calling of the conversation, and give the final answer after them.";

    // A service that cannot take tools refuses the request as invalid. Every other failure is no question of the form of the calls.
    private static readonly int[] refusedRequestStatuses = [400, 422];

    /// <inheritdoc />
    public async Task<AgentResult> RunAsync(IAgentTask task, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(task);

        session.SetTaskRequirements(task.Description);
        logger.Log(new(AgentEventKind.RunStarted, 0, task.Description));

        var state = await startAsync(task, cancellationToken);
        var outcome = audited(await runLoopAsync(state, task, cancellationToken));

        if (conversation is not null)
        {
            // The user goes on with a message that was cancelled as well, so the token of the run is not used here.
            await conversation.KeepAsync(task, state, outcome, CancellationToken.None);
        }

        var result = report(state, audited(outcome));

        log(state, AgentEventKind.RunCompleted, $"{result.Status}: {result.Summary}");
        await checkpointAsync(state, task, result);
        await recordAsync(state, task, result);

        return audited(result);
    }

    // The tools, the criteria, the reviewer and the conversation answer for themselves what goes wrong inside them, and with it an entry that
    // the audit log did not take. So the outcome looks at the log once more after each of them: a run whose log lacks an entry has not
    // succeeded, whatever it reached.
    private AgentResult audited(AgentResult result) =>
        monitor?.AuditFailure is { } failure ? result with { Status = AgentStatus.Failed, Summary = stoppedBy(failure) } : result;

    // A message of a conversation goes on where the messages before it ended. Every other run, and the first message, starts with the task alone.
    private async Task<AgentExecutionState> startAsync(IAgentTask task, CancellationToken cancellationToken)
    {
        if (conversation is not null && await conversation.ContinueAsync(task, instructionsOf, cancellationToken) is { } continued)
        {
            return continued;
        }

        var context = await buildContextAsync(task, cancellationToken);
        var state = new AgentExecutionState(new Conversation(instructionsOf(options.ToolCalls, context)), options.ToolCalls, context);

        state.Conversation.AddUserMessage(task.Description);

        return state;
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

    private async Task<string> buildContextAsync(IAgentTask task, CancellationToken cancellationToken)
    {
        if (contextBuilder is null)
        {
            return string.Empty;
        }

        try
        {
            return await contextBuilder.BuildAsync(task, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // The loop reports the cancellation as the outcome of the run.
            return string.Empty;
        }
    }

    private string instructionsOf(ToolCallForm form, string context)
    {
        var instructions = promptBuilder.Build(registry.Definitions, form);

        return context.Length == 0
            ? instructions
            : $"{instructions}{Environment.NewLine}{Environment.NewLine}{context}";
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
            return finish(state, AgentStatus.Failed, stoppedBy(exception));
        }
    }

    private static string stoppedBy(Exception exception) => $"The run stopped because of an unexpected error: {exception.Message}";

    private async Task<AgentResult?> runIterationAsync(AgentExecutionState state, CancellationToken cancellationToken)
    {
        compact(state);

        var (response, failure) = await completeAsync(state, cancellationToken);

        if (response is null)
        {
            return failure;
        }

        state.RecordAnswer(response.Usage);
        log(state, AgentEventKind.ModelResponded, $"Finish reason: {response.FinishReason}");

        // What the content filter withheld is not used in any way: neither its text nor its calls, which can be cut off or be what was withheld.
        if (response.FinishReason == FinishReason.ContentFilter)
        {
            return finish(state, AgentStatus.Failed, "The response was withheld by the content filter.");
        }

        var native = state.ToolCalls != ToolCallForm.Text;

        if (native && response.ToolCalls.Count > 0)
        {
            return await observeNativeAsync(state, response, cancellationToken);
        }

        if (string.IsNullOrWhiteSpace(response.Content))
        {
            return finish(state, AgentStatus.Failed, "The language model returned an empty response.");
        }

        state.Conversation.AddAssistantMessage(response.Content);

        // In the native form the text of a reply is never read for calls: a call in the text is a call in a form that the agent does not read.
        var parsed = native ? new ToolCallParseResult(response.Content.Trim(), [], []) : parser.Parse(response.Content, $"call-{state.Iteration}");

        // A model that knows another tool protocol sometimes writes its calls in that form, alone or beside calls that can be read.
        var attempt = ToolCallAttempt.Find(parsed.Text, registry.Definitions.Select(definition => definition.Name));

        // The markup of such a call is nothing that the model has to say.
        var text = attempt?.Text ?? parsed.Text;

        if (!parsed.IsFinalAnswer)
        {
            comment(state, text);

            // The other calls run. The model has to know that this one did not, or it counts on what the call was to do.
            if (attempt is not null)
            {
                parsed = parsed with { Errors = [.. parsed.Errors, attempt.DescribeBesideCalls()] };
            }

            return await observeAsync(state, parsed, cancellationToken);
        }

        if (response.FinishReason == FinishReason.Length)
        {
            comment(state, text);

            return finish(state, AgentStatus.Failed, "The response was cut off by the token limit.");
        }

        if (attempt is null)
        {
            return await acceptFinalAnswerAsync(state, parsed.Text, cancellationToken);
        }

        // Such a reply is no final answer: taken for one, it would be refused for what the task still lacks, or accepted with markup as its answer.
        // The model is told that nothing was executed, as it is for a tool call that cannot be read.
        comment(state, text);

        var problem = attempt.DescribeAlone(native);

        return native
            ? refuseUnreadableReply(state, problem)
            : await observeAsync(state, new(parsed.Text, [], [problem]), cancellationToken);
    }

    // The request of the native form carries the tools. A service that cannot take them refuses the first request, and the run then goes on
    // with the text protocol when its options allow it: the conversation starts again with the instructions that describe that protocol.
    private async Task<(LanguageModelResponse? Response, AgentResult? Failure)> completeAsync(
        AgentExecutionState state,
        CancellationToken cancellationToken)
    {
        while (true)
        {
            var request = state.Conversation.CreateRequest(options.Model, options.Temperature, options.MaxOutputTokens) with
            {
                Tools = state.ToolCalls == ToolCallForm.Text ? [] : registry.Definitions,
                Purpose = ModelCallPurposes.Agent,
            };

            log(state, AgentEventKind.ModelRequested, $"{request.Messages.Count} messages");

            try
            {
                return (await languageModel.CompleteAsync(request, cancellationToken), null);
            }
            catch (LanguageModelException exception) when (refusesTools(state, exception) && !cancellationToken.IsCancellationRequested)
            {
                log(
                    state,
                    AgentEventKind.NativeToolsRefused,
                    $"The service refused the tools of the request: {exception.Message} The run goes on with the text protocol.");

                state.FallBackToText(state.Conversation.WithInstructions(instructionsOf(ToolCallForm.Text, state.Context)));
            }
            catch (Exception exception) when (exception is not ResourceLimitException && !cancellationToken.IsCancellationRequested)
            {
                // A provider fails in more ways than it announces: the answer does not arrive in time, the connection breaks, or the answer cannot be read.
                var reason = exception is OperationCanceledException ? "The call did not finish in time." : exception.Message;

                return (null, finish(state, AgentStatus.Failed, $"Language model call failed: {reason}"));
            }
        }
    }

    // Before the model answered for the first time, a refusal is a refusal of the tools and not of what the model wrote.
    private static bool refusesTools(AgentExecutionState state, LanguageModelException exception) =>
        state.ToolCalls == ToolCallForm.Auto
        && exception.StatusCode is { } status
        && refusedRequestStatuses.Contains(status)
        && !state.ModelAnswered;

    private async Task<AgentResult?> observeNativeAsync(
        AgentExecutionState state,
        LanguageModelResponse response,
        CancellationToken cancellationToken)
    {
        state.Conversation.AddAssistantMessage(response.Content, response.ToolCalls);
        comment(state, response.Content);

        var succeeded = false;
        var position = 0;

        foreach (var native in response.ToolCalls)
        {
            position++;

            // The calls keep the identifiers of the agent in the events and in the audit log; the identifier of the provider binds the result.
            var id = $"call-{state.Iteration}-{position}";
            var (call, problem) = read(native, id);
            ToolResult result;

            if (call is null)
            {
                log(state, AgentEventKind.Warning, problem!);
                result = new(id, ToolStatus.Failed, problem!);
            }
            else
            {
                result = await executeAsync(state, call, cancellationToken);
            }

            succeeded |= result.Status == ToolStatus.Succeeded;
            state.Conversation.AddToolResult(
                native.Id,
                native.Name,
                $"{result.Status}{Environment.NewLine}{result.Content}",
                result.Status != ToolStatus.Succeeded);
        }

        state.RecordIterationOutcome(succeeded);

        return stopAfterFailures(state);
    }

    // The arguments of a native call are the text of a JSON object. A provider that lets a model write them freely can return anything else.
    private static (ToolCall? Call, string? Problem) read(NativeToolCall native, string id)
    {
        if (string.IsNullOrWhiteSpace(native.Name))
        {
            return (null, "The call names no tool, so nothing was executed. Call a tool by its name.");
        }

        var arguments = string.IsNullOrWhiteSpace(native.Arguments) ? "{}" : native.Arguments;

        try
        {
            var element = JsonElement.Parse(arguments);

            return element.ValueKind == JsonValueKind.Object
                ? (new ToolCall(id, native.Name, element), null)
                : (null, $"The arguments of the call of '{native.Name}' are not a JSON object, so nothing was executed. Give them as one JSON object.");
        }
        catch (JsonException exception)
        {
            return (null, $"The arguments of the call of '{native.Name}' are not valid JSON, so nothing was executed: {exception.Message}");
        }
    }

    private AgentResult? refuseUnreadableReply(AgentExecutionState state, string problem)
    {
        log(state, AgentEventKind.Warning, problem);
        state.Conversation.AddUserMessage(problem);
        state.RecordIterationOutcome(false);

        return stopAfterFailures(state);
    }

    private AgentResult? stopAfterFailures(AgentExecutionState state) =>
        state.ConsecutiveFailures >= options.MaxConsecutiveFailures
            ? finish(
                state,
                AgentStatus.Failed,
                $"Stopped after {state.ConsecutiveFailures} consecutive iterations without a successful tool call.")
            : null;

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

        return stopAfterFailures(state);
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
            + (state.ToolCalls == ToolCallForm.Text ? completionReminder : nativeCompletionReminder);

        comment(state, answer);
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
        // The call before this one can end normally although the run was cancelled while it ran. No further call starts then:
        // neither the next call of the same answer nor the next step of a composite call.
        cancellationToken.ThrowIfCancellationRequested();

        var described = ToolCallReport.Of(call);

        log(state, AgentEventKind.ToolStarted, $"{call.Name} ({call.Id})", described);

        // A composite call runs its steps as this runner runs every call: each one through the executor, reported, and recorded when it is refused.
        // Its steps are counted as calls, and the composite call itself not, so that every step counts once.
        var composite = registry.Find(call.Name) as ICompositeTool;
        var result = await executor.ExecuteAsync(
            composite is null ? call : call with { Steps = new StepDispatcher(this, state, call.Id, composite) },
            cancellationToken);

        if (composite is null)
        {
            state.RecordToolCall();
        }

        log(state, AgentEventKind.ToolCompleted, $"{call.Name} ({call.Id}): {result.Status}", described.EndedWith(result));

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

    // The text beside the calls of a model says what it is doing, and an answer that ends no run is still what the model had to say.
    private void comment(AgentExecutionState state, string text)
    {
        if (!string.IsNullOrWhiteSpace(text))
        {
            log(state, AgentEventKind.ModelCommented, text.Trim());
        }
    }

    private void log(AgentExecutionState state, AgentEventKind kind, string message, ToolCallReport? call = null) =>
        logger.Log(new(kind, state.Iteration, message) { Call = call });

    // The steps of a composite call belong to the iteration of the call, and carry the identifier of the call as their parent.
    private sealed class StepDispatcher(AgentRunner runner, AgentExecutionState state, string parent, ICompositeTool tool) : IToolCallDispatcher
    {
        public Task<ToolResult> DispatchAsync(ToolCall call, CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(call);

            // The registry checked the steps that the tool declares: each of them is a registered tool that runs by itself. Any other call is no step
            // of the tool. It could be a composite call, and a composite call inside another one is a second level, which the audit log does not have.
            if (!tool.StepNames.Contains(call.Name, StringComparer.Ordinal))
            {
                throw new InvalidOperationException(
                    $"The composite tool '{tool.Definition.Name}' dispatched '{call.Name}', which is not one of its steps: {string.Join(", ", tool.StepNames)}.");
            }

            return runner.executeAsync(state, call with { ParentId = parent }, cancellationToken);
        }
    }
}
