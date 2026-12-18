using MTPR.Agent.Core.Options;

namespace MTPR.Agent.Core.Models.Agents;

/// <summary>
/// Mutable state of a single agent run.
/// </summary>
/// <param name="conversation">Conversation shared with the language model.</param>
/// <param name="toolCalls">How the model calls the tools at the start of the run.</param>
public sealed class AgentExecutionState(Conversation conversation, ToolCallForm toolCalls = ToolCallForm.Text)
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
    /// Adds the tokens of a model call to the total.
    /// </summary>
    /// <param name="usage">Usage reported by the provider, or <c>null</c> when it reports none.</param>
    public void RecordUsage(TokenUsage? usage)
    {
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
