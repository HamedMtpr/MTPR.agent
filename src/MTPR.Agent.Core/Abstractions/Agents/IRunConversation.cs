using MTPR.Agent.Core.Models.Agents;
using MTPR.Agent.Core.Options;

namespace MTPR.Agent.Core.Abstractions.Agents;

/// <summary>
/// The conversation whose messages the runs of an agent answer: it starts the run of a message with what the messages before it left,
/// and keeps what the run leaves for the next message.
/// </summary>
public interface IRunConversation
{
    /// <summary>
    /// Starts the run of a message with the messages before it.
    /// </summary>
    /// <param name="task">The message of the user.</param>
    /// <param name="instructionsOf">Builds the instructions of the run for a form of the tool calls and the context that they carry.</param>
    /// <param name="cancellationToken">
    /// Token used to cancel the call. A cancelled call still returns a state, because the run reports its cancellation by itself.
    /// </param>
    /// <returns>
    /// The state with which the run starts, and which contains the message; <see langword="null"/> for the first message of the conversation,
    /// whose run starts as every other run does.
    /// </returns>
    Task<AgentExecutionState?> ContinueAsync(
        IAgentTask task,
        Func<ToolCallForm, string, string> instructionsOf,
        CancellationToken cancellationToken);

    /// <summary>
    /// Keeps what the run of a message left, whatever its outcome is.
    /// </summary>
    /// <param name="task">The message of the user.</param>
    /// <param name="state">The state with which the run ended.</param>
    /// <param name="result">The outcome of the run.</param>
    /// <param name="cancellationToken">Token used to cancel the call.</param>
    /// <returns>A task that completes when the next message can go on.</returns>
    Task KeepAsync(IAgentTask task, AgentExecutionState state, AgentResult result, CancellationToken cancellationToken);
}
