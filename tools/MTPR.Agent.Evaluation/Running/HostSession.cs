using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Exceptions;
using MTPR.Agent.Core.Models.Agents;
using MTPR.Agent.Evaluation.Scenarios;
using MTPR.Agent.Hosting;

namespace MTPR.Agent.Evaluation.Running;

/// <summary>
/// A session of the session host in this process.
/// </summary>
internal sealed class HostSession : IScenarioSession
{
    // The runner is the client of its sessions: it starts their runs, and answers in place of the user what the permissions leave to the user.
    private const string client = ScenarioRunner.Client;

    private readonly SessionHost host = new();
    private readonly Session session;
    private readonly Scenario scenario;
    private readonly EventRecorder events;

    /// <summary>
    /// Opens a session.
    /// </summary>
    /// <param name="scenario">The scenario whose runs work in the session.</param>
    /// <param name="options">The workspace, the settings, the knowledge and the checkpoints of the session.</param>
    /// <param name="events">Receives the execution log of the runs.</param>
    public HostSession(Scenario scenario, SessionOptions options, EventRecorder events)
    {
        this.scenario = scenario;
        this.events = events;
        session = host.Open(options);
    }

    /// <inheritdoc />
    public async Task<(AgentResult Outcome, int Approvals)> RunAsync(SessionTask task, ILanguageModel? model, CancellationToken cancellationToken)
    {
        var seen = session.LastSequence;
        SessionRun run;

        try
        {
            run = session.Start(task, model, client);
        }
        catch (HostingException exception) when (exception.InnerException is ConfigurationException)
        {
            throw new EvaluationException($"The settings of the scenario '{scenario.Name}' cannot be used. {exception.Message}", exception);
        }
        catch (HostingException exception)
        {
            throw new EvaluationException($"The agent cannot be assembled for the scenario '{scenario.Name}'. {exception.Message}", exception);
        }

        AgentResult? outcome = null;
        var approvals = 0;

        // A run that is stopped ends as cancelled. Its events are read to its end, so that its audit log is closed when the run is given up.
        using (cancellationToken.Register(run.Stop))
        {
            await foreach (var happened in session.ReadEventsAsync(seen, CancellationToken.None))
            {
                switch (happened)
                {
                    case AgentProgressEvent progress:
                        events.Log(progress.Event);
                        break;
                    case ApprovalRequestedEvent asked:
                        approvals++;
                        run.Answer(asked.Request.Id, scenario.Approve, client);
                        break;
                    case RunEndedEvent ended:
                        outcome = ended.Result;
                        break;
                }

                if (outcome is not null)
                {
                    break;
                }
            }
        }

        cancellationToken.ThrowIfCancellationRequested();

        return (outcome!, approvals);
    }

    /// <inheritdoc />
    public ValueTask DisposeAsync() => host.DisposeAsync();
}
