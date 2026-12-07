using MTPR.Agent.Core.Knowledge;
using MTPR.Agent.Core.Models.Agents;
using MTPR.Agent.Core.Models.Knowledge;
using MTPR.Agent.Core.Tests.TestDoubles;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Knowledge;

public sealed class RunJournalTests : UnitTest
{
    private readonly InMemoryMemoryStore store = new();

    [Fact]
    public async Task RecordAsync_Should_StoreTheTaskAndTheOutcomeOfTheRun()
    {
        var journal = new RunJournal(store, new FixedTimeProvider(KnowledgeTestData.Today));

        await journal.RecordAsync(
            new AgentTask("Add Subtract\n  to the calculator."),
            new AgentResult(AgentStatus.Succeeded, "  Subtract was added and verified.\n", 9),
            TestContext.Current.CancellationToken);

        store.Entries.Should().Equal(new MemoryEntry(
            MemoryKind.Run,
            "Add Subtract to the calculator.",
            "Succeeded: Subtract was added and verified.",
            KnowledgeTestData.Today));
        store.SaveTokens.Should().Equal(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task RecordAsync_Should_ShortenALongTaskAndALongSummary()
    {
        var journal = new RunJournal(store, new FixedTimeProvider(KnowledgeTestData.Today));

        await journal.RecordAsync(
            new AgentTask(new string('t', 500)),
            new AgentResult(AgentStatus.IterationLimitReached, new string('s', 5_000)),
            TestContext.Current.CancellationToken);

        var entry = store.Entries.Single();

        entry.Title.Should().Be($"{new string('t', 120)} [...]");
        entry.Content.Should().Be($"IterationLimitReached: {new string('s', 1_000)} [...]");
    }

    [Fact]
    public async Task RecordAsync_Should_Throw_When_TaskIsNull()
    {
        var journal = new RunJournal(store, TimeProvider.System);

        var act = () => journal.RecordAsync(null!, new AgentResult(AgentStatus.Succeeded, "done"), TestContext.Current.CancellationToken);

        await act.Should().ThrowAsync<ArgumentNullException>();
    }

    [Fact]
    public async Task RecordAsync_Should_Throw_When_ResultIsNull()
    {
        var journal = new RunJournal(store, TimeProvider.System);

        var act = () => journal.RecordAsync(new AgentTask("task"), null!, TestContext.Current.CancellationToken);

        await act.Should().ThrowAsync<ArgumentNullException>();
    }
}
