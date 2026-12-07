using MTPR.Agent.Core.Formatters;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Knowledge;

public sealed class MemoryFormatterTests : UnitTest
{
    [Fact]
    public void Format_Should_ShowDateKindTitleAndContentOfEveryEntry()
    {
        var actual = MemoryFormatter.Format(
        [
            KnowledgeTestData.Note("Build", "Use the Release configuration."),
            KnowledgeTestData.Run("Add Subtract", "Succeeded: Subtract was added.", daysAgo: 2)
        ]);

        actual.ReplaceLineEndings("\n").Split('\n').Should().Equal(
            "[2026-12-07 note] Build",
            "Use the Release configuration.",
            "",
            "[2026-12-05 run] Add Subtract",
            "Succeeded: Subtract was added.");
    }

    [Fact]
    public void Format_Should_ShowTheDateInUniversalTime()
    {
        var entry = KnowledgeTestData.Note("Late", "Stored late in the evening.") with
        {
            CreatedAt = new DateTimeOffset(2026, 12, 7, 23, 30, 0, TimeSpan.FromHours(-5))
        };

        var actual = MemoryFormatter.Format([entry]);

        actual.Should().StartWith("[2026-12-08 note] Late");
    }

    [Fact]
    public void Format_Should_ReturnNothing_When_ThereAreNoEntries()
    {
        MemoryFormatter.Format([]).Should().BeEmpty();
    }
}
