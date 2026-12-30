using System.Text.Json.Nodes;
using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Abstractions.Agents;
using MTPR.Agent.Core.Abstractions.Knowledge;
using MTPR.Agent.Core.Configuration;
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
    private readonly AgentConversation? conversation;
    private readonly int answered;
    private AgentResult? result;
    private IReadOnlyList<string>? changedPaths;

    private SessionRun(Session session, RunStart start, SessionOptions options, SessionHostOptions hostOptions, SessionEventLog log, AgentAssembly assembly)
    {
        this.session = session;
        this.log = log;
        this.assembly = assembly;
        conversation = start.Message?.Conversation;
        answered = conversation?.Turns.Count ?? 0;

        // The source of the token holds no timer and no other token, so nothing of it needs to be released when the run ends.
        CancellationTokenSource source = new();

        stopping = source.Token;
        stop = source.Cancel;
        Id = start.Id;
        Work = start.Task;
        Client = start.Client;
        Message = start.Message?.Position;
        desk = new(log, Id, hostOptions.ApprovalTimeout, hostOptions.TimeProvider, (kind, data) => assembly.Audit(Id, kind, data));

        RunLogger logger = new(log, Id);
        var knowledge = options.Knowledge is { } known ? WorkspaceKnowledgeFactory.Create(session.Workspace, known, logger) : null;

        work = assemble(assembly, start, desk, logger, knowledge, options.CheckpointDirectory);
        assembly.Audit(Id, "session.run.started", describe(start));
        StartedAt = log.Append((sequence, time) => new RunStartedEvent(sequence, time, Id, Work, Client) { Message = Message }).Time;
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
    /// Gets which message the run answers; <see langword="null"/> for a run that is not part of a conversation.
    /// </summary>
    public SessionMessage? Message { get; }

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
    /// Gets the files that the answer to a message changed, relative to the workspace; an empty entry means a change whose location is unknown.
    /// <see langword="null"/> while the run works, and for a run that is not part of a conversation.
    /// </summary>
    public IReadOnlyList<string>? ChangedPaths
    {
        get
        {
            lock (gate)
            {
                return changedPaths;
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
    /// <exception cref="HostingException">The agent cannot be assembled with the settings of the run, or its audit log cannot be written.</exception>
    internal static SessionRun Create(Session session, RunStart start, SessionOptions options, SessionHostOptions hostOptions, SessionEventLog log)
    {
        AgentAssembly assembly;

        try
        {
            assembly = AgentAssembly.Start(start.Configuration, session.Workspace, hostOptions.TimeProvider);
        }
        catch (ArgumentException exception)
        {
            throw refused(exception);
        }

        try
        {
            return new(session, start, options, hostOptions, log, assembly);
        }
        catch (Exception exception)
        {
            // Nothing of the run works yet. Whatever keeps it from being assembled, such as an audit log that does not take its first entry,
            // is why it does not start, and whoever started it learns that.
            assembly.Dispose();

            throw refused(exception);
        }
    }

    /// <summary>
    /// Lets the run work, apart from the caller.
    /// </summary>
    internal void Begin() => _ = Task.Run(workAsync);

    // The message of an exception about an argument ends with the name of a parameter, which says nothing to whoever starts a run.
    private static HostingException refused(Exception reason) => new(reason.Message.Split(" (Parameter '")[0], reason);

    private static Func<CancellationToken, Task<AgentResult>> assemble(
        AgentAssembly assembly,
        RunStart start,
        IApprovalService approvals,
        IAgentLogger logger,
        IWorkspaceKnowledge? knowledge,
        string? checkpointDirectory)
    {
        var task = start.Task;

        if (task.Kind == SessionTaskKind.Workflow)
        {
            var workflow = assembly.CreateWorkflowRunner(approvals, logger);

            return token => workflow.RunAsync(task.Identifier, task.Text, token);
        }

        // The session refuses a task of the agent without a model, so only a workflow has none.
        var model = start.Model!;

        if (task.Kind is SessionTaskKind.Coding or SessionTaskKind.Message)
        {
            var coding = assembly.CreateCodingRunner(model, approvals, logger, knowledge, start.Message?.Conversation);

            return token => coding.RunAsync(new AgentTask(task.Text), token);
        }

        // The session refuses an engineering task when it keeps no checkpoints.
        var engineering = assembly.CreateEngineeringRunner(model, approvals, logger, knowledge, checkpointDirectory!);

        return task.Kind == SessionTaskKind.Engineering
            ? token => engineering.RunAsync(task.ToEngineeringTask(), token)
            : token => engineering.ResumeAsync(task.Identifier, token);
    }

    private JsonObject describe(RunStart start)
    {
        JsonObject data = new()
        {
            ["session"] = session.Id,
            ["task"] = Work.Kind.ToString(),
            ["identifier"] = Work.Identifier,
            ["client"] = Client,
        };

        if (Message is { } message)
        {
            data["conversation"] = message.Conversation;
            data["message"] = message.Number;
        }

        // They hold a permission mode and numbers, and they explain why the run was not asked, or was stopped, where another one was not.
        if (start.OwnSettings.Count > 0)
        {
            data["settings"] = start.OwnSettings.DeepClone();
        }

        return data;
    }

    private async Task workAsync()
    {
        AgentResult ended;

        try
        {
            // The audit log is complete before the end is known, so whoever reads it after the end reads all of it.
            using (assembly)
            {
                ended = await work(stopping);
            }
        }
        catch (Exception exception)
        {
            // The agent answers its failures with a result. What it throws instead, such as the continuation of a task that has
            // no checkpoint, ends the run as failed, with the reason that the agent gave. An audit log that cannot be written or closed
            // does the same: a run whose end nobody learns would keep its session busy for ever.
            ended = new(AgentStatus.Failed, exception.Message);
        }

        // A run that failed before its agent began did not become a part of the conversation, and changed nothing.
        IReadOnlyList<string>? changed = conversation is null ? null : [.. conversation.Turns.Skip(answered).SelectMany(turn => turn.ChangedPaths)];

        // The run gets its result while the session takes note of the end. So whoever sees the result can start the next run at once: that waits
        // until the session is free.
        session.Ended(() =>
        {
            lock (gate)
            {
                result = ended;
                changedPaths = changed;
            }

            log.Append((sequence, time) => new RunEndedEvent(sequence, time, Id, ended) { ChangedPaths = changed });
        });
        completion.SetResult(ended);
    }
}
