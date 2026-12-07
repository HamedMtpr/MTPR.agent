using MTPR.Agent.Core.Abstractions.Agents;
using MTPR.Agent.Core.Abstractions.Knowledge;
using MTPR.Agent.Core.Builders;
using MTPR.Agent.Core.Models.Agents;
using MTPR.Agent.Core.Models.Knowledge;

namespace MTPR.Agent.Core.Knowledge;

/// <summary>
/// Stores the task and the outcome of every run in the memory of the agent.
/// </summary>
/// <param name="store">Keeps the memory.</param>
/// <param name="timeProvider">The clock that dates the entry.</param>
public sealed class RunJournal(IMemoryStore store, TimeProvider timeProvider) : IRunJournal
{
    private const int maxTitleCharacters = 120;
    private const int maxSummaryCharacters = 1_000;

    /// <inheritdoc />
    public Task RecordAsync(IAgentTask task, AgentResult result, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(task);
        ArgumentNullException.ThrowIfNull(result);

        return store.SaveAsync(
            new(
                MemoryKind.Run,
                ContextText.Shorten(ContextText.SingleLine(task.Description), maxTitleCharacters),
                $"{result.Status}: {ContextText.Shorten(result.Summary.Trim(), maxSummaryCharacters)}",
                timeProvider.GetUtcNow()),
            cancellationToken);
    }
}
