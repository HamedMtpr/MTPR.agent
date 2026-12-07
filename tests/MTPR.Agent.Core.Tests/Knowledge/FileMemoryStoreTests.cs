using MTPR.Agent.Core.Knowledge;
using MTPR.Agent.Core.Models.Knowledge;
using MTPR.Agent.Core.Tests.Tools;

namespace MTPR.Agent.Core.Tests.Knowledge;

public sealed class FileMemoryStoreTests : WorkspaceTestBase
{
    private string memoryFile => PathOf("state/memory.json");

    [Fact]
    public async Task ReadAsync_Should_ReturnNothing_When_FileDoesNotExist()
    {
        var actual = await createStore().ReadAsync(TestContext.Current.CancellationToken);

        actual.Should().BeEmpty();
        File.Exists(memoryFile).Should().BeFalse();
    }

    [Fact]
    public async Task SaveAsync_Should_CreateTheFileAndItsDirectory_AndKeepEveryProperty()
    {
        var note = KnowledgeTestData.Note("Build", "Use the Release configuration.");
        var run = new MemoryEntry(MemoryKind.Run, "Add Subtract", "Succeeded: done.", new DateTimeOffset(2026, 12, 7, 23, 30, 0, TimeSpan.FromHours(3.5)));

        await createStore().SaveAsync(note, TestContext.Current.CancellationToken);
        await createStore().SaveAsync(run, TestContext.Current.CancellationToken);

        // Another store reads the same file, as the next run of the agent does.
        var actual = await createStore().ReadAsync(TestContext.Current.CancellationToken);

        actual.Should().Equal(note, run);
        File.Exists($"{memoryFile}.tmp").Should().BeFalse();

        var json = await File.ReadAllTextAsync(memoryFile, TestContext.Current.CancellationToken);

        json.Should().Contain("\"version\": 1").And.Contain("\"kind\": \"Note\"").And.Contain("\"title\": \"Add Subtract\"");
    }

    [Fact]
    public async Task SaveAsync_Should_ReplaceTheNoteWithTheSameTitle()
    {
        var store = createStore();

        await store.SaveAsync(KnowledgeTestData.Note("Build", "old"), TestContext.Current.CancellationToken);
        await store.SaveAsync(KnowledgeTestData.Note("Tests", "kept"), TestContext.Current.CancellationToken);
        await store.SaveAsync(KnowledgeTestData.Run("Build", "a run with the title of the note"), TestContext.Current.CancellationToken);
        await store.SaveAsync(KnowledgeTestData.Note("BUILD", "new"), TestContext.Current.CancellationToken);

        var actual = await store.ReadAsync(TestContext.Current.CancellationToken);

        actual.Select(entry => $"{entry.Kind} {entry.Title}: {entry.Content}").Should().Equal(
            "Note Tests: kept",
            "Run Build: a run with the title of the note",
            "Note BUILD: new");
    }

    [Fact]
    public async Task SaveAsync_Should_AlwaysAddTheOutcomeOfARun()
    {
        var store = createStore();

        await store.SaveAsync(KnowledgeTestData.Note("Task", "a note"), TestContext.Current.CancellationToken);
        await store.SaveAsync(KnowledgeTestData.Run("Task", "first"), TestContext.Current.CancellationToken);
        await store.SaveAsync(KnowledgeTestData.Run("Task", "second"), TestContext.Current.CancellationToken);

        var actual = await store.ReadAsync(TestContext.Current.CancellationToken);

        actual.Select(entry => entry.Content).Should().Equal("a note", "first", "second");
    }

    [Fact]
    public async Task SaveAsync_Should_DropTheOldestEntries_When_LimitIsExceeded()
    {
        var store = createStore(maxEntries: 2);

        await store.SaveAsync(KnowledgeTestData.Note("One", "1"), TestContext.Current.CancellationToken);
        await store.SaveAsync(KnowledgeTestData.Note("Two", "2"), TestContext.Current.CancellationToken);
        await store.SaveAsync(KnowledgeTestData.Note("Three", "3"), TestContext.Current.CancellationToken);

        var actual = await store.ReadAsync(TestContext.Current.CancellationToken);

        actual.Select(entry => entry.Title).Should().Equal("Two", "Three");
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("{ \"entries\": [] }")]
    [InlineData("{ \"version\": 1 }")]
    [InlineData("{ \"version\": 2, \"entries\": [] }")]
    [InlineData("{ \"version\": 1, \"entries\": null }")]
    [InlineData("{ \"version\": 1, \"entries\": [null] }")]
    [InlineData("{ \"version\": 1, \"entries\": [{ \"kind\": \"Note\", \"content\": \"c\", \"createdAt\": \"2026-12-07T00:00:00+00:00\" }] }")]
    [InlineData("{ \"version\": 1, \"entries\": [{ \"kind\": \"Note\", \"title\": null, \"content\": \"c\", \"createdAt\": \"2026-12-07T00:00:00+00:00\" }] }")]
    [InlineData("{ \"version\": 1, \"entries\": [{ \"kind\": \"Dream\", \"title\": \"t\", \"content\": \"c\", \"createdAt\": \"2026-12-07T00:00:00+00:00\" }] }")]
    public async Task ReadAsync_Should_Throw_AndLeaveTheFileAlone_When_ItCannotBeUnderstood(string content)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(memoryFile)!);
        await File.WriteAllTextAsync(memoryFile, content, TestContext.Current.CancellationToken);
        var store = createStore();

        var read = () => store.ReadAsync(TestContext.Current.CancellationToken);
        var save = () => store.SaveAsync(KnowledgeTestData.Note("Build", "new"), TestContext.Current.CancellationToken);

        (await read.Should().ThrowAsync<InvalidDataException>()).WithMessage("*memory.json*cannot be understood*");
        await save.Should().ThrowAsync<InvalidDataException>();

        // A file that might hold the notes of the user is never overwritten.
        (await File.ReadAllTextAsync(memoryFile, TestContext.Current.CancellationToken)).Should().Be(content);
    }

    [Fact]
    public async Task ReadAsync_Should_ReadAFileThatWasWrittenByHand()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(memoryFile)!);
        await File.WriteAllTextAsync(
            memoryFile,
            """
            {
              "version": 1,
              "entries": [
                { "kind": "note", "title": "Build", "content": "By hand.", "createdAt": "2026-12-07T09:30:00+00:00" }
              ]
            }
            """,
            TestContext.Current.CancellationToken);

        var actual = await createStore().ReadAsync(TestContext.Current.CancellationToken);

        actual.Should().Equal(KnowledgeTestData.Note("Build", "By hand."));
    }

    [Fact]
    public async Task SaveAsync_Should_Throw_When_EntryIsNull()
    {
        var act = () => createStore().SaveAsync(null!, TestContext.Current.CancellationToken);

        await act.Should().ThrowAsync<ArgumentNullException>();
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public void Constructor_Should_Throw_When_PathIsBlank(string path)
    {
        var act = () => new FileMemoryStore(path, 10);

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Constructor_Should_Throw_When_LimitIsNotPositive()
    {
        var act = () => new FileMemoryStore(memoryFile, 0);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    private FileMemoryStore createStore(int maxEntries = 10) => new(memoryFile, maxEntries);
}
