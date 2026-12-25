using MTPR.Agent.Core.Options;

namespace MTPR.Agent.Core.Models.Agents;

/// <summary>
/// Mutable state of a single agent run.
/// </summary>
/// <param name="conversation">Conversation shared with the language model.</param>
/// <param name="toolCalls">How the model calls the tools at the start of the run.</param>
/// <param name="context">The context of the task that the instructions of the conversation carry; empty when they carry none.</param>
public sealed class AgentExecutionState(Conversation conversation, ToolCallForm toolCalls = ToolCallForm.Text, string context = "")
{
    /// <summary>
    /// Gets the conversation shared with the language model.
    /// </summary>
    public Conversation Conversation { get; private set; } = conversation;

    /// <summary>
    /// Gets how the model calls the tools: <see cref="ToolCallForm.Auto"/> becomes <see cref="ToolCallForm.Text"/> when the service
    /// refuses the tools of the first request.
    /// </summary>
    public ToolCallForm ToolCalls { get; private set; } = toolCalls;

    /// <summary>
    /// Gets the context of the task that the instructions of the conversation carry, so that instructions that replace them can carry it as well.
    /// </summary>
    public string Context { get; } = context;

    /// <summary>
    /// Gets whether the model answered in this conversation, in this run or in an earlier one. A service that answered took the tools.
    /// </summary>
    public bool ModelAnswered { get; private set; }

    /// <summary>
    /// Gets the number of loop iterations started so far.
    /// </summary>
    public int Iteration { get; private set; }

    /// <summary>
    /// Gets the number of tools invoked so far.
    /// </summary>
    public int ToolCallCount { get; private set; }

    /// <summary>
    /// Gets the number of consecutive iterations in which no tool call succeeded.
    /// </summary>
    public int ConsecutiveFailures { get; private set; }

    /// <summary>
    /// Gets the tokens consumed by all model calls so far.
    /// </summary>
    public TokenUsage Usage { get; private set; } = new(0, 0);

    /// <summary>
    /// Creates the state of the next run of the same conversation: how the model calls the tools, the context of the instructions
    /// and whether the model answered stay, and everything that a run counts starts again.
    /// </summary>
    /// <param name="continued">The conversation with which the next run starts.</param>
    /// <returns>The state of the next run.</returns>
    public AgentExecutionState Next(Conversation continued)
    {
        ArgumentNullException.ThrowIfNull(continued);

        return new(continued, ToolCalls, Context) { ModelAnswered = ModelAnswered };
    }

    /// <summary>
    /// Starts the next loop iteration.
    /// </summary>
    public void BeginIteration()
    {
        Iteration++;
    }

    /// <summary>
    /// Goes on with the text protocol, in a conversation whose instructions describe it.
    /// </summary>
    /// <param name="restarted">The conversation that continues the run: the instructions of the text protocol and the messages so far.</param>
    public void FallBackToText(Conversation restarted)
    {
        ArgumentNullException.ThrowIfNull(restarted);

        Conversation = restarted;
        ToolCalls = ToolCallForm.Text;
    }

    /// <summary>
    /// Records that the model answered, and adds the tokens of the call to the total.
    /// </summary>
    /// <param name="usage">Usage reported by the provider, or <c>null</c> when it reports none.</param>
    public void RecordAnswer(TokenUsage? usage)
    {
        ModelAnswered = true;

        if (usage is null)
        {
            return;
        }

        Usage = new(
            Usage.PromptTokens + usage.PromptTokens,
            Usage.CompletionTokens + usage.CompletionTokens);
    }

    /// <summary>
    /// Counts a tool invocation.
    /// </summary>
    public void RecordToolCall()
    {
        ToolCallCount++;
    }

    /// <summary>
    /// Records whether the iteration made progress.
    /// </summary>
    /// <param name="succeeded"><c>true</c> when at least one tool call succeeded.</param>
    public void RecordIterationOutcome(bool succeeded)
    {
        ConsecutiveFailures = succeeded ? 0 : ConsecutiveFailures + 1;
    }
}
