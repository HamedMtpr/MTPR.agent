using System.Text.Json;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Models.Knowledge;
using MTPR.Agent.Core.Tests.TestDoubles;
using MTPR.Agent.Core.Tests.Tools;
using MTPR.Agent.Core.Tools;

namespace MTPR.Agent.Core.Tests.Knowledge;

public sealed class MemoryToolTests : WorkspaceTestBase
{
    private readonly InMemoryMemoryStore store = new();

    [Fact]
    public async Task Remember_Should_StoreANote_WithATitleOnOneLineAndTheCurrentTime()
    {
        var tool = new RememberTool(store, new FixedTimeProvider(KnowledgeTestData.Today));

        var actual = await tool.ExecuteAsync(
            CreateCall("remember", """{ "title": "  Build\n command ", "content": "\n Use the Release configuration. \n" }"""),
            TestContext.Current.CancellationToken);

        actual.Should().Be(new ToolResult("call-1", ToolStatus.Succeeded, "Remembered: Build command"));
        store.Entries.Should().Equal(new MemoryEntry(MemoryKind.Note, "Build command", "Use the Release configuration.", KnowledgeTestData.Today));
    }

    [Theory]
    [InlineData("", "content")]
    [InlineData("   ", "content")]
    [InlineData("title", "")]
    [InlineData("title", "  \n ")]
    public async Task Remember_Should_Fail_When_TitleOrContentIsBlank(string title, string content)
    {
        var actual = await remember(title, content);

        actual.Status.Should().Be(ToolStatus.Failed);
        actual.Content.Should().Be("A note needs a title of at most 120 characters and content of at most 2000 characters.");
        store.Entries.Should().BeEmpty();
    }

    [Theory]
    [InlineData(121, 10)]
    [InlineData(10, 2_001)]
    public async Task Remember_Should_Fail_When_TitleOrContentIsTooLong(int titleLength, int contentLength)
    {
        var actual = await remember(new string('t', titleLength), new string('c', contentLength));

        actual.Status.Should().Be(ToolStatus.Failed);
        store.Entries.Should().BeEmpty();
    }

    [Fact]
    public async Task Remember_Should_AcceptTheLongestTitleAndContent()
    {
        var actual = await remember(new string('t', 120), new string('c', 2_000));

        actual.Status.Should().Be(ToolStatus.Succeeded);
        store.Entries.Should().ContainSingle();
    }

    [Fact]
    public async Task Recall_Should_ReturnTheEntriesThatMatchTheQuery_BestMatchFirst()
    {
        store.Entries.AddRange(
        [
            KnowledgeTestData.Note("Style", "Use file-scoped namespaces.", daysAgo: 3),
            KnowledgeTestData.Note("Build", "Build with the Release configuration.", daysAgo: 2),
            KnowledgeTestData.Run("Fix the build", "Succeeded: the build works again.", daysAgo: 1)
        ]);

        var actual = await recall("""{ "query": "how to build" }""");

        actual.Status.Should().Be(ToolStatus.Succeeded);
        titles(actual).Should().Equal("[2026-12-05 note] Build", "[2026-12-06 run] Fix the build");
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("{ \"query\": \"  \" }")]
    public async Task Recall_Should_ReturnTheLatestEntries_When_NoQueryIsGiven(string arguments)
    {
        store.Entries.AddRange(Enumerable.Range(1, 12).Select(index => KnowledgeTestData.Note($"Note {index}", "text", daysAgo: index)));

        var actual = await recall(arguments);

        titles(actual).Should().HaveCount(10).And.StartWith("[2026-12-06 note] Note 1").And.EndWith("[2026-11-27 note] Note 10");
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("{ \"query\": \"invoice\" }")]
    public async Task Recall_Should_SayThatNothingIsRemembered(string arguments)
    {
        store.Entries.Add(KnowledgeTestData.Note("Build", "Use Release."));
        store.Entries.RemoveAll(_ => arguments == "{}");

        var actual = await recall(arguments);

        actual.Should().Be(new ToolResult("call-1", ToolStatus.Succeeded, "Nothing is remembered about this."));
    }

    [Fact]
    public void Definitions_Should_NameTheTools()
    {
        new RememberTool(store, TimeProvider.System).Definition.Name.Should().Be("remember");
        new RecallTool(store).Definition.Name.Should().Be("recall");
    }

    private Task<ToolResult> remember(string title, string content) =>
        new RememberTool(store, new FixedTimeProvider(KnowledgeTestData.Today))
            .ExecuteAsync(CreateCall("remember", JsonSerializer.Serialize(new { title, content })), TestContext.Current.CancellationToken);

    private Task<ToolResult> recall(string arguments) =>
        new RecallTool(store).ExecuteAsync(CreateCall("recall", arguments), TestContext.Current.CancellationToken);

    private static IEnumerable<string> titles(ToolResult result) =>
        result.Content.ReplaceLineEndings("\n").Split('\n').Where(line => line.StartsWith('['));
}
