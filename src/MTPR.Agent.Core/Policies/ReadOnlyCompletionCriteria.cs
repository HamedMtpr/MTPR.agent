using MTPR.Agent.Core.Abstractions.Coding;
using MTPR.Agent.Core.Models.Coding;

namespace MTPR.Agent.Core.Policies;

/// <summary>
/// The completion criteria of an agent that only reads. Such an agent can neither build nor test, and a run that changed nothing
/// has nothing to verify, so it completes with its answer. As soon as the session knows of a change, which a rule can allow,
/// the criteria for changes apply.
/// </summary>
/// <param name="changes">The criteria that a run with changes has to meet.</param>
internal sealed class ReadOnlyCompletionCriteria(ICompletionCriteria changes) : ICompletionCriteria
{
    /// <inheritdoc />
    public async Task<IReadOnlyList<string>> GetUnmetAsync(CodingSession session, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(session);

        return session.ChangedPaths.Count == 0 ? [] : await changes.GetUnmetAsync(session, cancellationToken);
    }
}
