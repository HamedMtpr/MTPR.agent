using System.Text.Json.Nodes;
using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Abstractions.Agents;
using MTPR.Agent.Core.Abstractions.Knowledge;
using MTPR.Agent.Core.Configuration;
using MTPR.Agent.Core.Exceptions;
using MTPR.Agent.Core.Factories;
using MTPR.Agent.Core.Models.Agents;

namespace MTPR.Agent.Hosting;

/// <summary>
/// One run of a session: the agent works on a task in the workspace of the session, reports what it does as events of the session,
/// and leaves the requests for approval of the user to the clients of the session.
/// </summary>
public sealed class SessionRun
{
    private readonly Lock gate = new();
    private readonly AgentAssembly assembly;
    private readonly ApprovalDesk desk;
    private readonly Func<CancellationToken, Task<AgentResult>> work;
    private readonly CancellationToken stopping;
    private readonly Action stop;
    private readonly TaskCompletionSource<AgentResult> completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly Session session;
    private readonly SessionEventLog log;
    private AgentResult? result;

    private SessionRun(
        Session session,
        string id,
        SessionTask task,
        ILanguageModel? model,
        string client,
        SessionOptions options,
        SessionHostOptions hostOptions,
        SessionEventLog log,
        AgentAssembly assembly)
    {
        this.session = session;
        this.log = log;
        this.assembly = assembly;

        // The source of the token holds no timer and no other token, so nothing of it needs to be released when the run ends.
        CancellationTokenSource source = new();

        stopping = source.Token;
        stop = source.Cancel;
        Id = id;
        Work = task;
        Client = client;
        desk = new(log, id, hostOptions.ApprovalTimeout, hostOptions.TimeProvider, (kind, data) => assembly.Audit(id, kind, data));

        RunLogger logger = new(log, id);
        var knowledge = options.Knowledge is { } known ? WorkspaceKnowledgeFactory.Create(session.Workspace, known, logger) : null;

        work = assemble(assembly, task, model, desk, logger, knowledge, options.CheckpointDirectory);
        assembly.Audit(
            id,
            "session.run.started",
            new JsonObject { ["session"] = session.Id, ["task"] = task.Kind.ToString(), ["identifier"] = task.Identifier, ["client"] = client });
        StartedAt = log.Append((sequence, time) => new RunStartedEvent(sequence, time, id, task, client)).Time;
    }

    /// <summary>
    /// Gets the identifier of the run, unique in its session.
    /// </summary>
    public string Id { get; }

    /// <summary>
    /// Gets the identifier of the session of the run.
    /// </summary>
    public string SessionId => session.Id;

    /// <summary>
    /// Gets what the run works on.
    /// </summary>
    public SessionTask Work { get; }

    /// <summary>
    /// Gets the client that started the run.
    /// </summary>
    public string Client { get; }

    /// <summary>
    /// Gets when the run started.
    /// </summary>
    public DateTimeOffset StartedAt { get; }

    /// <summary>
    /// Gets the settings that the run works with.
    /// </summary>
    public AgentConfiguration Configuration => assembly.Configuration;

    /// <summary>
    /// Gets whether the run still works.
    /// </summary>
    public RunState State => Result is null ? RunState.Running : RunState.Ended;

    /// <summary>
    /// Gets how the run ended; <see langword="null"/> while it works.
    /// </summary>
    public AgentResult? Result
    {
        get
        {
            lock (gate)
            {
                return result;
            }
        }
    }

    /// <summary>
    /// Gets the result of the run, once it ended. The event of its end is in the events of the session by then.
    /// </summary>
    public Task<AgentResult> Completion => completion.Task;

    /// <summary>
    /// Gets the requests for approval that wait for an answer.
    /// </summary>
    public IReadOnlyList<ApprovalRequest> PendingApprovals => desk.Pending;

    /// <summary>
    /// Stops the run. The agent ends it as cancelled at its next step; a request for approval that waits takes no answer any more.
    /// Stopping a run that ended changes nothing.
    /// </summary>
    public void Stop() => stop();

    /// <summary>
    /// Answers a request for approval of the run.
    /// </summary>
    /// <param name="approval">The identifier of the request.</param>
    /// <param name="approved">Whether the action is approved.</param>
    /// <param name="client">The client that answers; the audit log records it.</param>
    /// <returns>What became of the answer.</returns>
    public ApprovalAnswerOutcome Answer(string approval, bool approved, string client)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(approval);
        ArgumentException.ThrowIfNullOrWhiteSpace(client);

        return desk.Answer(approval, approved, client);
    }

    /// <summary>
    /// Assembles a run. Nothing of it works yet.
    /// </summary>
    /// <exception cref="HostingException">The settings of the run cannot be used, or the agent cannot be assembled with them.</exception>
    internal static SessionRun Create(
        Session session,
        string id,
        SessionTask task,
        ILanguageModel? model,
        string client,
        SessionOptions options,
        SessionHostOptions hostOptions,
        SessionEventLog log)
    {
        AgentAssembly assembly;

        try
        {
            assembly = AgentAssembly.Start(options.Settings, session.Workspace, hostOptions.TimeProvider);
        }
        catch (ConfigurationException exception)
        {
            throw new HostingException(exception.Message, exception);
        }
        catch (ArgumentException exception)
        {
            throw new HostingException(exception.Message, exception);
        }

        try
        {
            return new(session, id, task, model, client, options, hostOptions, log, assembly);
        }
        catch (ArgumentException exception)
        {
            assembly.Dispose();

            throw new HostingException(exception.Message, exception);
        }
    }

    /// <summary>
    /// Lets the run work, apart from the caller.
    /// </summary>
    internal void Begin() => _ = Task.Run(workAsync);

    private static Func<CancellationToken, Task<AgentResult>> assemble(
        AgentAssembly assembly,
        SessionTask task,
        ILanguageModel? model,
        IApprovalService approvals,
        IAgentLogger logger,
        IWorkspaceKnowledge? knowledge,
        string? checkpointDirectory)
    {
        if (task.Kind == SessionTaskKind.Workflow)
        {
            var workflow = assembly.CreateWorkflowRunner(approvals, logger);

            return token => workflow.RunAsync(task.Identifier, task.Text, token);
        }

        // The session refuses a task of the agent without a model, so only a workflow has none.
        if (task.Kind == SessionTaskKind.Coding)
        {
            var coding = assembly.CreateCodingRunner(model!, approvals, logger, knowledge);

            return token => coding.RunAsync(new AgentTask(task.Text), token);
        }

        // The session refuses an engineering task when it keeps no checkpoints.
        var engineering = assembly.CreateEngineeringRunner(model!, approvals, logger, knowledge, checkpointDirectory!);

        return task.Kind == SessionTaskKind.Engineering
            ? token => engineering.RunAsync(task.ToEngineeringTask(), token)
            : token => engineering.ResumeAsync(task.Identifier, token);
    }

    private async Task workAsync()
    {
        AgentResult ended;

        try
        {
            ended = await work(stopping);
        }
        catch (Exception exception)
        {
            // The agent answers its failures with a result. What it throws instead, such as the continuation of a task that has
            // no checkpoint, ends the run as failed, with the reason that the agent gave.
            ended = new(AgentStatus.Failed, exception.Message);
        }

        // The audit log is complete before the end is known, so whoever reads it after the end reads all of it.
        assembly.Dispose();

        lock (gate)
        {
            result = ended;
        }

        session.Ended(() => log.Append((sequence, time) => new RunEndedEvent(sequence, time, Id, ended)));
        completion.SetResult(ended);
    }
}
