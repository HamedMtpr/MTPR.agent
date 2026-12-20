using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Models.Agents;
using MTPR.Agent.Hosting;

namespace MTPR.Agent.Evaluation.Running;

/// <summary>
/// The session in which the runs of one scenario work: a session of the session host in this process, or a session of the agent service,
/// which the runner drives through the protocol as any client does. A recorded run has the same outcome in both.
/// </summary>
internal interface IScenarioSession : IAsyncDisposable
{
    /// <summary>
    /// Runs a task and follows it to its end. The runner answers in place of the user what the permissions leave to the user.
    /// </summary>
    /// <param name="task">The task.</param>
    /// <param name="model">The model that answers the agent; <see langword="null"/> for a workflow, which calls none.</param>
    /// <param name="cancellationToken">Stops the run, which then ends as cancelled; the call throws once the run ended.</param>
    /// <returns>How the run ended, and the number of requests that the permissions left to the user.</returns>
    /// <exception cref="EvaluationException">The run cannot start with the settings of the scenario.</exception>
    Task<(AgentResult Outcome, int Approvals)> RunAsync(SessionTask task, ILanguageModel? model, CancellationToken cancellationToken);
}
