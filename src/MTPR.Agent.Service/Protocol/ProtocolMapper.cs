using MTPR.Agent.Client;
using MTPR.Agent.Core.Models.Agents;
using MTPR.Agent.Core.Models.Coding;
using MTPR.Agent.Core.Models.Monitoring;
using MTPR.Agent.Core.Models.Repositories;
using MTPR.Agent.Hosting;

namespace MTPR.Agent.Service.Protocol;

/// <summary>
/// Turns what the session host knows into the messages of the protocol. A message holds names and values, never the types of the agent,
/// so that the agent can change without a change of the protocol.
/// </summary>
internal static class ProtocolMapper
{
    public static SessionInfo SessionOf(Session session)
    {
        // A run can start, ask for an approval and end while its session is described. The runs are read after the number of the last event, so
        // whatever the events up to that one told is in them already, and a client that begins with this description takes the events after it
        // for the news. The run that works is found among them, because one that was read apart from them could have ended meanwhile.
        var last = session.LastSequence;
        RunInfo[] runs = [.. session.Runs.Select(RunOf)];

        return new(session.Id, session.Workspace, runs.LastOrDefault(run => run.Result is null)?.Id, last, runs);
    }

    public static RunInfo RunOf(SessionRun run)
    {
        // The result is read once, so a run that ends meanwhile is not described as one that works and has a result.
        var result = run.Result;

        return new(
            run.Id,
            run.SessionId,
            TaskOf(run.Work, run.Message),
            run.Client,
            run.StartedAt,
            ServiceProtocol.NameOf(result is null ? RunState.Running : RunState.Ended),
            result is null ? null : ResultOf(result, run.ChangedPaths),
            [.. run.PendingApprovals.Select(ApprovalOf)]);
    }

    public static TaskInfo TaskOf(SessionTask task, SessionMessage? message) =>
        new(ServiceProtocol.NameOf(task.Kind), task.Text, ServiceProtocol.NameOf(task.EngineeringKind), task.Target, task.Identifier)
        {
            Conversation = message?.Conversation,
            Message = message?.Number,
        };

    public static ResultInfo ResultOf(AgentResult result, IReadOnlyList<string>? changedFiles) =>
        new(ServiceProtocol.NameOf(result.Status), result.Summary, result.Iterations, result.Report is { } report ? UsageOf(report) : null)
        {
            ChangedFiles = changedFiles,
        };

    public static UsageInfo UsageOf(RunReport report) =>
        new(
            report.Duration.TotalSeconds,
            report.ModelDuration.TotalSeconds,
            report.ToolDuration.TotalSeconds,
            report.CommandDuration.TotalSeconds,
            report.ModelCalls,
            report.ModelRetries,
            report.PromptTokens,
            report.CompletionTokens,
            report.TokensAreEstimated,
            report.Cost,
            report.Currency,
            report.ToolCalls,
            report.Commands);

    public static CountsInfo CountsOf(RunCounts counts) =>
        new(counts.ModelCalls, counts.ModelRetries, counts.ToolCalls, counts.DeniedCalls);

    public static ApprovalInfo ApprovalOf(ApprovalRequest request) =>
        new(request.Id, request.Run, request.Action, request.Details, request.RequestedAt, request.ExpiresAt)
        {
            Changes = [.. request.Changes.Select(ChangeOf)],
        };

    public static ToolCallInfo CallOf(ToolCallReport call) =>
        new(call.Id, call.Tool, call.Arguments)
        {
            Parent = call.ParentId,
            Status = call.Status is { } status ? ServiceProtocol.NameOf(status) : null,
            Result = call.Result,
            Changes = [.. call.Changes.Select(ChangeOf)],
            FurtherChanges = call.FurtherChanges,
            Diagnostics = [.. call.Diagnostics.Select(DiagnosticOf)],
            Tests = call.Tests is { } tests ? TestsOf(tests) : null,
        };

    public static ChangeInfo ChangeOf(FileChange change) =>
        new(change.Path, ServiceProtocol.NameOf(change.ChangeType), change.AddedLines, change.DeletedLines, change.Difference) { OldPath = change.OldPath };

    public static DiagnosticInfo DiagnosticOf(BuildDiagnostic diagnostic) =>
        new(diagnostic.File, diagnostic.Line, diagnostic.Column, diagnostic.Severity, diagnostic.Code, diagnostic.Message);

    public static TestsInfo TestsOf(TestSummary tests) =>
        new(tests.Executed, tests.Failed, tests.Skipped, [.. tests.Failures.Select(failure => new FailedTestInfo(failure.Name, failure.Message))]);

    public static ServiceEvent EventOf(SessionEvent happened) =>
        happened switch
        {
            RunStartedEvent started => new()
            {
                Sequence = started.Sequence,
                Type = ServiceEventTypes.RunStarted,
                Time = started.Time,
                Run = started.Run,
                Task = TaskOf(started.Task, started.Message),
                Client = started.Client,
            },
            AgentProgressEvent progress => new()
            {
                Sequence = progress.Sequence,
                Type = ServiceEventTypes.Agent,
                Time = progress.Time,
                Run = progress.Run,
                Kind = ServiceProtocol.NameOf(progress.Event.Kind),
                Iteration = progress.Event.Iteration,
                Message = progress.Event.Message,
                Counts = progress.Event.Counts is { } counts ? CountsOf(counts) : null,
                Call = progress.Event.Call is { } call ? CallOf(call) : null,
            },
            ApprovalRequestedEvent asked => new()
            {
                Sequence = asked.Sequence,
                Type = ServiceEventTypes.ApprovalRequested,
                Time = asked.Time,
                Run = asked.Run,
                Approval = ApprovalOf(asked.Request),
            },
            ApprovalAnsweredEvent answered => new()
            {
                Sequence = answered.Sequence,
                Type = ServiceEventTypes.ApprovalAnswered,
                Time = answered.Time,
                Run = answered.Run,
                ApprovalId = answered.Approval,
                Approved = answered.Approved,
                Client = answered.Client,
            },
            ApprovalExpiredEvent expired => new()
            {
                Sequence = expired.Sequence,
                Type = ServiceEventTypes.ApprovalExpired,
                Time = expired.Time,
                Run = expired.Run,
                ApprovalId = expired.Approval,
            },
            _ => endOf((RunEndedEvent)happened),
        };

    private static ServiceEvent endOf(RunEndedEvent ended) =>
        new()
        {
            Sequence = ended.Sequence,
            Type = ServiceEventTypes.RunEnded,
            Time = ended.Time,
            Run = ended.Run,
            Result = ResultOf(ended.Result, ended.ChangedPaths),
        };
}
