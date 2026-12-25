using System.Globalization;
using System.Text.Json.Nodes;
using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Models.Repositories;

namespace MTPR.Agent.Hosting;

/// <summary>
/// Leaves the requests for approval of one run to the clients of its session. A request becomes an event, and the run waits
/// until a client answers it, until it expires, or until the run stops. The first answer decides, and a request that expires counts as denied.
/// </summary>
/// <param name="log">The events of the session.</param>
/// <param name="run">The run that asks.</param>
/// <param name="timeout">How long a request waits; <see cref="Timeout.InfiniteTimeSpan"/> to wait until the run stops.</param>
/// <param name="timeProvider">The clock of the requests and of their expiry.</param>
/// <param name="audit">Writes an entry to the audit log of the run: what was decided, and by which client.</param>
internal sealed class ApprovalDesk(
    SessionEventLog log,
    string run,
    TimeSpan timeout,
    TimeProvider timeProvider,
    Action<string, JsonObject> audit) : IApprovalService
{
    private readonly Lock gate = new();
    private readonly Dictionary<string, Entry> entries = new(StringComparer.Ordinal);

    private enum EntryState
    {
        Waiting,
        Decided,
        Closed,
    }

    /// <summary>
    /// Gets the requests that wait for an answer.
    /// </summary>
    public IReadOnlyList<ApprovalRequest> Pending
    {
        get
        {
            lock (gate)
            {
                return [.. entries.Values.Where(entry => entry.State == EntryState.Waiting).Select(entry => entry.Request)];
            }
        }
    }

    /// <inheritdoc />
    public Task<bool> RequestApprovalAsync(string action, string details, CancellationToken cancellationToken) =>
        RequestApprovalAsync(action, details, [], cancellationToken);

    /// <inheritdoc />
    public async Task<bool> RequestApprovalAsync(string action, string details, IReadOnlyList<FileChange> changes, CancellationToken cancellationToken)
    {
        var entry = open(action, details, changes);

        // An expiry after the answer finds the request decided, and changes nothing.
        using var expiry = entry.Request.ExpiresAt is null
            ? null
            : timeProvider.CreateTimer(_ => decide(entry, Decision.Expired), null, timeout, Timeout.InfiniteTimeSpan);

        try
        {
            var decision = await entry.Decided.Task.WaitAsync(cancellationToken);

            record(entry.Request, decision);

            return decision.Approved;
        }
        catch (OperationCanceledException)
        {
            // The run stopped while it waited. Its request takes no answer any more.
            lock (gate)
            {
                entry.State = EntryState.Closed;
            }

            throw;
        }
    }

    /// <summary>
    /// Answers a request.
    /// </summary>
    /// <param name="approval">The identifier of the request.</param>
    /// <param name="approved">Whether the action is approved.</param>
    /// <param name="client">The client that answers.</param>
    /// <returns>What became of the answer.</returns>
    public ApprovalAnswerOutcome Answer(string approval, bool approved, string client)
    {
        Entry? entry;

        lock (gate)
        {
            entries.TryGetValue(approval, out entry);
        }

        if (entry is null)
        {
            return ApprovalAnswerOutcome.NotFound;
        }

        return decide(entry, new(approved, client)) ? ApprovalAnswerOutcome.Accepted : ApprovalAnswerOutcome.NotWaiting;
    }

    private Entry open(string action, string details, IReadOnlyList<FileChange> changes)
    {
        var now = timeProvider.GetUtcNow();

        lock (gate)
        {
            var id = string.Create(CultureInfo.InvariantCulture, $"{run}-approval-{entries.Count + 1}");
            Entry entry = new(new(id, run, action, details, now, timeout == Timeout.InfiniteTimeSpan ? null : now + timeout) { Changes = changes });

            entries.Add(id, entry);
            log.Append((sequence, time) => new ApprovalRequestedEvent(sequence, time, run, entry.Request));

            return entry;
        }
    }

    // A decision and its event happen together, so the events show one decision for a request, and show it before what the run does next.
    private bool decide(Entry entry, Decision decision)
    {
        lock (gate)
        {
            if (entry.State != EntryState.Waiting)
            {
                return false;
            }

            entry.State = EntryState.Decided;
            log.Append<SessionEvent>((sequence, time) => decision.Client is { } client
                ? new ApprovalAnsweredEvent(sequence, time, run, entry.Request.Id, decision.Approved, client)
                : new ApprovalExpiredEvent(sequence, time, run, entry.Request.Id));
            entry.Decided.SetResult(decision);

            return true;
        }
    }

    // The agent records every answer it gets. The audit log learns here who gave it, or that nobody did.
    private void record(ApprovalRequest request, Decision decision)
    {
        if (decision.Client is { } client)
        {
            audit(
                "session.approval.answered",
                new JsonObject { ["approval"] = request.Id, ["action"] = request.Action, ["approved"] = decision.Approved, ["client"] = client });
        }
        else
        {
            audit("session.approval.expired", new JsonObject { ["approval"] = request.Id, ["action"] = request.Action });
        }
    }

    private sealed record Decision(bool Approved, string? Client)
    {
        public static Decision Expired { get; } = new(false, null);
    }

    private sealed class Entry(ApprovalRequest request)
    {
        public ApprovalRequest Request { get; } = request;

        public TaskCompletionSource<Decision> Decided { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public EntryState State { get; set; }
    }
}
