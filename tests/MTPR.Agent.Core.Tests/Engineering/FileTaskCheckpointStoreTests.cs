using MTPR.Agent.Core.Engineering;
using MTPR.Agent.Core.Models.Agents;
using MTPR.Agent.Core.Models.Engineering;
using MTPR.Agent.Core.Tests.Tools;

namespace MTPR.Agent.Core.Tests.Engineering;

public sealed class FileTaskCheckpointStoreTests : WorkspaceTestBase
{
    private string directory => PathOf(Path.Combine("state", "tasks"));

    [Fact]
    public async Task FindAsync_Should_ReturnNull_When_TheTaskHasNoCheckpoint()
    {
        var actual = await createStore().FindAsync("task-1", TestContext.Current.CancellationToken);

        actual.Should().BeNull();
        Directory.Exists(directory).Should().BeFalse();
    }

    [Fact]
    public async Task SaveAsync_Should_CreateTheFileAndItsDirectory_AndKeepEveryProperty()
    {
        var checkpoint = EngineeringTestData.Checkpoint();

        await createStore().SaveAsync(checkpoint, TestContext.Current.CancellationToken);

        // Another store reads the same file, as the runner that continues the task does.
        var actual = await createStore().FindAsync("task-1", TestContext.Current.CancellationToken);

        actual.Should().BeEquivalentTo(checkpoint, options => options.WithStrictOrdering());
        File.Exists(Path.Combine(directory, "task-1.json.tmp")).Should().BeFalse();

        var json = await File.ReadAllTextAsync(Path.Combine(directory, "task-1.json"), TestContext.Current.CancellationToken);

        json.Should().Contain("\"version\": 1").And.Contain("\"kind\": \"BugFix\"").And.Contain("\"status\": \"IterationLimitReached\"");

        // What is derived from other properties is not written.
        json.Should().NotContain("isBaseline");
    }

    [Fact]
    public async Task SaveAsync_Should_KeepATaskThatIsInProgress_WithoutAStatusABaseCommitAndAPullRequest()
    {
        var checkpoint = EngineeringTestData.Checkpoint(status: null) with { ReviewBaseCommit = null, PullRequest = null, Plan = [], TestRuns = [] };

        await createStore().SaveAsync(checkpoint, TestContext.Current.CancellationToken);
        var actual = await createStore().FindAsync("task-1", TestContext.Current.CancellationToken);

        actual.Should().BeEquivalentTo(checkpoint);
        actual!.Status.Should().BeNull();
    }

    [Fact]
    public async Task SaveAsync_Should_ReplaceTheEarlierCheckpointOfTheTask()
    {
        var store = createStore();

        await store.SaveAsync(EngineeringTestData.Checkpoint(), TestContext.Current.CancellationToken);
        await store.SaveAsync(EngineeringTestData.Checkpoint(status: AgentStatus.Succeeded) with { Runs = 2 }, TestContext.Current.CancellationToken);

        var actual = await store.FindAsync("task-1", TestContext.Current.CancellationToken);

        actual!.Status.Should().Be(AgentStatus.Succeeded);
        actual.Runs.Should().Be(2);
        Directory.GetFiles(directory).Should().ContainSingle();
    }

    [Fact]
    public async Task ListAsync_Should_ReturnTheCheckpoints_TheLatestSavedFirst()
    {
        var store = createStore();

        await store.SaveAsync(EngineeringTestData.Checkpoint("older", updatedAt: EngineeringTestData.Started.AddHours(1)), TestContext.Current.CancellationToken);
        await store.SaveAsync(EngineeringTestData.Checkpoint("newest", updatedAt: EngineeringTestData.Started.AddHours(3)), TestContext.Current.CancellationToken);
        await store.SaveAsync(EngineeringTestData.Checkpoint("b-same", updatedAt: EngineeringTestData.Started.AddHours(2)), TestContext.Current.CancellationToken);
        await store.SaveAsync(EngineeringTestData.Checkpoint("a-same", updatedAt: EngineeringTestData.Started.AddHours(2)), TestContext.Current.CancellationToken);

        var actual = await store.ListAsync(TestContext.Current.CancellationToken);

        actual.Select(checkpoint => checkpoint.Id).Should().Equal("newest", "a-same", "b-same", "older");
    }

    [Fact]
    public async Task ListAsync_Should_ReturnNothing_When_TheDirectoryDoesNotExist()
    {
        var actual = await createStore().ListAsync(TestContext.Current.CancellationToken);

        actual.Should().BeEmpty();
    }

    [Fact]
    public async Task ListAsync_Should_LeaveOutWhatIsNotACheckpoint()
    {
        var store = createStore();

        await store.SaveAsync(EngineeringTestData.Checkpoint("good"), TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(Path.Combine(directory, "broken.json"), "not json", TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(Path.Combine(directory, "notes.txt"), "text", TestContext.Current.CancellationToken);
        File.Copy(Path.Combine(directory, "good.json"), Path.Combine(directory, "copy.json"));

        var actual = await store.ListAsync(TestContext.Current.CancellationToken);

        actual.Select(checkpoint => checkpoint.Id).Should().Equal("good");
    }

    [Theory]
    [InlineData("not json", "invalid")]
    [InlineData("null", "does not contain a checkpoint of a known version")]
    [InlineData("{ \"version\": 2, \"task\": TASK }", "does not contain a checkpoint of a known version")]
    [InlineData("{ \"version\": 1 }", "missing required properties")]
    [InlineData("{ \"version\": 1, \"task\": null }", "task")]
    [InlineData("{ \"version\": 1, \"task\": TASK[\"id\": \"task-1\" => \"id\": \"task-2\"] }", "the complete checkpoint of the task that it is named after")]
    [InlineData("{ \"version\": 1, \"task\": TASK[\"kind\": \"BugFix\" => \"kind\": \"Dream\"] }", "kind")]
    [InlineData("{ \"version\": 1, \"task\": TASK[\"kind\": \"BugFix\" => \"kind\": 2] }", "kind")]
    [InlineData("{ \"version\": 1, \"task\": TASK[\"description\": \"d\" => \"description\": null] }", "description")]
    [InlineData("{ \"version\": 1, \"task\": TASK[\"plan\": [] => \"plan\": [null]] }", "the complete checkpoint")]
    [InlineData("{ \"version\": 1, \"task\": TASK[\"changedPaths\": [] => \"changedPaths\": [null]] }", "the complete checkpoint")]
    [InlineData("{ \"version\": 1, \"task\": TASK[\"packageUpgrades\": [] => \"packageUpgrades\": [null]] }", "the complete checkpoint")]
    [InlineData("{ \"version\": 1, \"task\": TASK[\"testRuns\": [] => \"testRuns\": [null]] }", "the complete checkpoint")]
    [InlineData("{ \"version\": 1, \"task\": TASK[\"testRuns\": [] => \"testRuns\": [RUN \"failedTests\": [null] }]] }", "the complete checkpoint")]
    [InlineData("{ \"version\": 1, \"task\": TASK[\"testRuns\": [] => \"testRuns\": [RUN \"failedTests\": [], \"failedIdentities\": [null] }]] }", "the complete checkpoint")]
    [InlineData("{ \"version\": 1, \"task\": TASK[\"testRuns\": [] => \"testRuns\": [RUN \"failedTests\": [], \"failedIdentities\": null }]] }", "the complete checkpoint")]
    [InlineData("{ \"version\": 1, \"task\": TASK[\"testRuns\": [] => \"testRuns\": [RUN \"failedTests\": [], \"failedIdentities\": [{ \"name\": \"Pays\" }] }]] }", "missing required properties")]
    public async Task FindAsync_Should_Throw_When_TheFileCannotBeUnderstood(string template, string reason)
    {
        Directory.CreateDirectory(directory);
        await File.WriteAllTextAsync(Path.Combine(directory, "task-1.json"), expand(template), TestContext.Current.CancellationToken);

        var act = () => createStore().FindAsync("task-1", TestContext.Current.CancellationToken);

        (await act.Should().ThrowAsync<InvalidDataException>())
            .WithMessage($"The checkpoint file '{Path.Combine(directory, "task-1.json")}' cannot be understood: *{reason}*");
    }

    [Fact]
    public async Task FindAsync_Should_ReadTheSmallestCompleteCheckpoint()
    {
        Directory.CreateDirectory(directory);
        await File.WriteAllTextAsync(Path.Combine(directory, "task-1.json"), expand("{ \"version\": 1, \"task\": TASK }"), TestContext.Current.CancellationToken);

        var actual = await createStore().FindAsync("task-1", TestContext.Current.CancellationToken);

        actual!.Kind.Should().Be(EngineeringTaskKind.BugFix);
        actual.Status.Should().BeNull();
    }

    [Fact]
    public async Task FindAsync_Should_ReadATestRun_ThatOnlyNamesItsFailedTests()
    {
        // An earlier version wrote the names alone. The task can be continued, and nothing is made up about which tests they were.
        const string template = "{ \"version\": 1, \"task\": TASK[\"testRuns\": [] => \"testRuns\": [RUN \"failedTests\": [\"Pays\"] }]] }";
        Directory.CreateDirectory(directory);
        await File.WriteAllTextAsync(Path.Combine(directory, "task-1.json"), expand(template), TestContext.Current.CancellationToken);

        var actual = await createStore().FindAsync("task-1", TestContext.Current.CancellationToken);

        var run = actual!.TestRuns.Should().ContainSingle().Which;
        run.FailedTests.Should().Equal("Pays");
        run.FailedIdentities.Should().BeEmpty();
    }

    [Theory]
    [InlineData("")]
    [InlineData("../outside")]
    [InlineData("a/b")]
    [InlineData("task 1")]
    public async Task FindAsync_Should_Throw_When_TheIdentifierIsNotValid(string taskId)
    {
        var act = () => createStore().FindAsync(taskId, TestContext.Current.CancellationToken);

        await act.Should().ThrowAsync<ArgumentException>();
    }

    [Fact]
    public async Task SaveAsync_Should_Throw_When_TheIdentifierIsNotValid_OrTheCheckpointIsNull()
    {
        var withoutCheckpoint = () => createStore().SaveAsync(null!, TestContext.Current.CancellationToken);
        var withInvalidId = () => createStore().SaveAsync(EngineeringTestData.Checkpoint("../outside"), TestContext.Current.CancellationToken);

        await withoutCheckpoint.Should().ThrowAsync<ArgumentNullException>();
        await withInvalidId.Should().ThrowAsync<ArgumentException>();
        Directory.Exists(directory).Should().BeFalse();
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public void Constructor_Should_Throw_When_DirectoryIsBlank(string path)
    {
        var act = () => new FileTaskCheckpointStore(path);

        act.Should().Throw<ArgumentException>();
    }

    private FileTaskCheckpointStore createStore() => new(directory);

    // 'TASK' is the smallest complete checkpoint; 'TASK[old => new]' is that checkpoint with one part replaced. 'RUN' is the start of a test run,
    // up to its failed tests.
    private static string expand(string template)
    {
        const string task =
            "{ \"id\": \"task-1\", \"description\": \"d\", \"kind\": \"BugFix\", \"target\": \"\", \"status\": null, \"summary\": \"\","
            + " \"runs\": 1, \"iterations\": 0, \"createdAt\": \"2026-12-08T09:00:00+00:00\", \"updatedAt\": \"2026-12-08T09:00:00+00:00\","
            + " \"plan\": [], \"progressNotes\": \"\", \"changedPaths\": [], \"reviewBaseCommit\": null, \"testRuns\": [],"
            + " \"packageUpgrades\": [], \"pullRequest\": null }";
        const string run = "{ \"changesBefore\": 0, \"target\": \"\", \"filter\": \"\", \"succeeded\": false, \"testCount\": 1,";

        var start = template.IndexOf("TASK[", StringComparison.Ordinal);

        if (start < 0)
        {
            return template.Replace("TASK", task, StringComparison.Ordinal);
        }

        var end = template.LastIndexOf(']');
        var parts = template[(start + 5)..end].Split(" => ");

        return string.Concat(
            template.AsSpan(0, start),
            task.Replace(parts[0], parts[1].Replace("RUN", run, StringComparison.Ordinal), StringComparison.Ordinal),
            template.AsSpan(end + 1));
    }
}
