using MTPR.Agent.Core.Knowledge;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Knowledge;

public sealed class RelevanceRankerTests : UnitTest
{
    [Fact]
    public void Rank_Should_ReturnOnlyItemsThatContainAWordOfTheQuery()
    {
        string[] items = ["parse the project file", "run the tests", "write a file"];

        var actual = RelevanceRanker.Rank(items, item => item, "file", limit: 10);

        actual.Should().BeEquivalentTo(["parse the project file", "write a file"]);
    }

    [Fact]
    public void Rank_Should_PreferItemsThatMatchMoreWords()
    {
        string[] items = ["validate a message", "validate a commit message", "generate a report"];

        var actual = RelevanceRanker.Rank(items, item => item, "validate commit message", limit: 10);

        actual.Should().Equal("validate a commit message", "validate a message");
    }

    [Fact]
    public void Rank_Should_PreferTheRareWord()
    {
        // Every text contains 'tool'; only one contains 'coverage'.
        string[] items = ["tool that reads", "tool that writes", "coverage of a file", "tool that lists"];

        var actual = RelevanceRanker.Rank(items, item => item, "coverage tool", limit: 1);

        actual.Should().Equal("coverage of a file");
    }

    [Fact]
    public void Rank_Should_PreferTheShorterText_When_BothContainTheWordOnce()
    {
        string[] items =
        [
            "the review collects the changes from git and many other details about the workspace and its history",
            "the review of changes"
        ];

        var actual = RelevanceRanker.Rank(items, item => item, "review", limit: 10);

        actual.Should().Equal(items[1], items[0]);
    }

    [Fact]
    public void Rank_Should_KeepTheGivenOrder_When_ItemsAreEquallyRelevant()
    {
        string[] items = ["build project", "build project", "test project"];

        var actual = RelevanceRanker.Rank([0, 1, 2], index => items[index], "build", limit: 10);

        actual.Should().Equal(0, 1);
    }

    [Fact]
    public void Rank_Should_MatchSingularAndPlural()
    {
        string[] items = ["the type of a commit", "the scope"];

        var actual = RelevanceRanker.Rank(items, item => item, "commit types", limit: 10);

        actual.Should().Equal("the type of a commit");
    }

    [Fact]
    public void Rank_Should_MatchTheWordsInsideIdentifiers()
    {
        string[] items = ["CommitMessageValidator", "ProjectParser"];

        var actual = RelevanceRanker.Rank(items, item => item, "validate commit message", limit: 10);

        actual.Should().Equal("CommitMessageValidator");
    }

    [Theory]
    [InlineData("msbuild")]
    [InlineData("MSBuild")]
    [InlineData("build")]
    public void Rank_Should_MatchAnIdentifier_WrittenAsOneWordOrByItsWords(string query)
    {
        string[] items = ["Reads MSBuild project files", "Reads a solution"];

        var actual = RelevanceRanker.Rank(items, item => item, query, limit: 10);

        actual.Should().Equal("Reads MSBuild project files");
    }

    [Fact]
    public void Rank_Should_ReturnAtMostTheLimit()
    {
        string[] items = ["file one", "file two", "file three"];

        var actual = RelevanceRanker.Rank(items, item => item, "file", limit: 2);

        actual.Should().HaveCount(2);
    }

    [Fact]
    public void Rank_Should_MultiplyTheRelevanceByTheWeightOfTheItem()
    {
        string[] items = ["parse project", "parse project file"];

        var unweighted = RelevanceRanker.Rank(items, item => item, "parse project", limit: 10);
        var weighted = RelevanceRanker.Rank(items, item => item, item => item == items[0] ? 0.1 : 1, "parse project", limit: 10);

        unweighted.Should().Equal(items[0], items[1]);
        weighted.Should().Equal(items[1], items[0]);
    }

    [Theory]
    [InlineData("")]
    [InlineData("+ - ?")]
    public void Rank_Should_ReturnNothing_When_QueryHasNoWords(string query)
    {
        var actual = RelevanceRanker.Rank(["a text"], item => item, query, limit: 10);

        actual.Should().BeEmpty();
    }

    [Fact]
    public void Rank_Should_ReturnNothing_When_ThereAreNoItems()
    {
        var actual = RelevanceRanker.Rank<string>([], item => item, "query", limit: 10);

        actual.Should().BeEmpty();
    }

    [Fact]
    public void Rank_Should_ReturnNothing_When_EveryTextIsEmpty()
    {
        var actual = RelevanceRanker.Rank(["", ""], item => item, "query", limit: 10);

        actual.Should().BeEmpty();
    }
}
