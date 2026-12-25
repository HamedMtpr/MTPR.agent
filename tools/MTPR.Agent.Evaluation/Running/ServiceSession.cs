using MTPR.Agent.Client;
using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Models.Agents;
using MTPR.Agent.Core.Models.Monitoring;
using MTPR.Agent.Evaluation.Scenarios;
using MTPR.Agent.Hosting;
using MTPR.Agent.Service;

namespace MTPR.Agent.Evaluation.Running;

/// <summary>
/// A session of an agent service that the runner starts for one run of a scenario, with the settings of that run, and drives through
/// the protocol: it starts the runs over HTTP, follows their events, answers their requests for approval, and reads how they ended.
/// </summary>
internal sealed class ServiceSession : IScenarioSession
{
    private readonly ServiceHost service;
    private readonly AgentServiceClient client;
    private readonly string session;
    private readonly Scenario scenario;
    private readonly EventRecorder events;
    private readonly ModelHolder models;

    private ServiceSession(ServiceHost service, AgentServiceClient client, string session, Scenario scenario, EventRecorder events, ModelHolder models)
    {
        this.service = service;
        this.client = client;
        this.session = session;
        this.scenario = scenario;
        this.events = events;
        this.models = models;
    }

    /// <summary>
    /// Starts a service with the settings of a run, and opens a session in it.
    /// </summary>
    /// <param name="scenario">The scenario whose runs work in the session.</param>
    /// <param name="layout">The directories of the run; the service keeps its data next to them.</param>
    /// <param name="options">The workspace, the settings, the knowledge and the checkpoints of the session.</param>
    /// <param name="events">Receives the execution log of the runs.</param>
    /// <param name="cancellationToken">Cancels the start.</param>
    /// <returns>The session, which the caller disposes to stop the service.</returns>
    public static async Task<ServiceSession> OpenAsync(
        Scenario scenario,
        RunLayout layout,
        SessionOptions options,
        EventRecorder events,
        CancellationToken cancellationToken)
    {
        ModelHolder models = new();

        // The runs of the service call the model of the evaluation, so the service needs neither a provider nor a key.
        var service = await ServiceHost.StartAsync(
            new()
            {
                SettingsFiles = options.Settings.Files,
                DataDirectory = layout.Service,
                Address = new("http://127.0.0.1:9/"),
                Environment = options.Settings.Environment,
                Models = () => models.Current!,
            },
            cancellationToken);
        AgentServiceClient client = new(service.Handshake, ScenarioRunner.Client);
        var knowledge = options.Knowledge is { } known ? new KnowledgeRequest(known.KnowledgeDirectories, known.MemoryFile) : null;
        var opened = await client.OpenSessionAsync(new(options.Workspace, knowledge, options.CheckpointDirectory), cancellationToken);

        return new(service, client, opened.Id, scenario, events, models);
    }

    /// <inheritdoc />
    public async Task<(AgentResult Outcome, int Approvals)> RunAsync(SessionTask task, ILanguageModel? model, CancellationToken cancellationToken)
    {
        var seen = (await client.GetSessionAsync(session, CancellationToken.None)).LastSequence;
        RunInfo run;

        models.Current = model;

        try
        {
            run = await client.StartRunAsync(session, requestOf(task), CancellationToken.None);
        }
        catch (AgentServiceException exception)
        {
            throw new EvaluationException($"The agent service cannot start the run of the scenario '{scenario.Name}'. {exception.Message}", exception);
        }

        ResultInfo? outcome = null;
        var approvals = 0;
        Task stopping = Task.CompletedTask;

        // A run that is stopped ends as cancelled. Its events are read to its end, so that its audit log is closed when the run is given up.
        using (cancellationToken.Register(() => stopping = client.StopRunAsync(session, run.Id, CancellationToken.None)))
        {
            await foreach (var happened in client.FollowAsync(session, seen, CancellationToken.None))
            {
                switch (happened.Type)
                {
                    case ServiceEventTypes.Agent:
                        events.Log(new(Enum.Parse<AgentEventKind>(happened.Kind!, ignoreCase: true), happened.Iteration!.Value, happened.Message!));
                        break;
                    case ServiceEventTypes.ApprovalRequested:
                        approvals++;
                        await client.AnswerAsync(session, run.Id, happened.Approval!.Id, scenario.Approve, CancellationToken.None);
                        break;
                    case ServiceEventTypes.RunEnded:
                        outcome = happened.Result;
                        break;
                }

                if (outcome is not null)
                {
                    break;
                }
            }
        }

        await stopping;
        cancellationToken.ThrowIfCancellationRequested();

        return (ResultOf(outcome!), approvals);
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        client.Dispose();
        await service.DisposeAsync();
    }

    private static TaskRequest requestOf(SessionTask task) =>
        task.Kind switch
        {
            SessionTaskKind.Coding => TaskRequest.Coding(task.Text),
            SessionTaskKind.Engineering => TaskRequest.Engineering(task.Text, ServiceProtocol.NameOf(task.EngineeringKind), task.Target, task.Identifier),
            SessionTaskKind.Message => TaskRequest.Message(task.Text, task.StartsConversation),
            _ => TaskRequest.Continuation(task.Identifier),
        };

    /// <summary>
    /// Turns how a run ended, as the protocol tells it, into the result of the agent. The protocol tells what a run used in numbers;
    /// what the evaluation does not count, such as the use of every model and of every tool, is left empty.
    /// </summary>
    /// <param name="result">How the run ended.</param>
    /// <returns>The result.</returns>
    internal static AgentResult ResultOf(ResultInfo result) =>
        new(
            Enum.Parse<AgentStatus>(result.Status, ignoreCase: true),
            result.Summary,
            result.Iterations,
            result.Usage is { } usage ? reportOf(usage) : null);

    private static RunReport reportOf(UsageInfo usage) =>
        new(
            TimeSpan.FromSeconds(usage.DurationSeconds),
            usage.ModelCalls,
            usage.ModelRetries,
            TimeSpan.FromSeconds(usage.ModelSeconds),
            usage.PromptTokens,
            usage.CompletionTokens,
            usage.Cost,
            usage.Currency,
            usage.ToolCalls,
            TimeSpan.FromSeconds(usage.ToolSeconds),
            usage.Commands,
            TimeSpan.FromSeconds(usage.CommandSeconds),
            [new(string.Empty, usage.ModelCalls, usage.PromptTokens, usage.CompletionTokens, usage.TokensEstimated, usage.Cost)],
            []);

    /// <summary>
    /// The model that answers the run that starts next.
    /// </summary>
    private sealed class ModelHolder
    {
        public ILanguageModel? Current { get; set; }
    }
}
