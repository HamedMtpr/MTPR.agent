using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Models.Coding;
using MTPR.Agent.Core.Runners;
using MTPR.Agent.Core.Tests.TestDoubles;
using MTPR.Agent.Core.Tools;

namespace MTPR.Agent.Core.Tests.Tools;

/// <summary>
/// Reads the history of a real Git repository with the operations that an investigation uses, and creates a branch for a task.
/// </summary>
public sealed class GitHistoryIntegrationTests : WorkspaceTestBase, IDisposable
{
    private readonly ProcessCommandRunner commands = new();

    public new void Dispose()
    {
        foreach (var file in Directory.EnumerateFiles(Root, "*", SearchOption.AllDirectories))
        {
            File.SetAttributes(file, FileAttributes.Normal);
        }

        base.Dispose();
    }

    [Fact]
    public async Task HistoryOperations_Should_NameTheCommitThatChangedALine()
    {
        await createHistoryAsync();
        var tool = new GitTool(PathPolicy, commands, new StubApprovalService(approved: false), Root);

        var log = await execute(tool, """{ "operation": "log", "paths": ["src/Price.cs"] }""");
        var blame = await execute(tool, """{ "operation": "blame", "paths": ["src/Price.cs"], "lines": "2,2" }""");
        var summary = await execute(tool, """{ "operation": "show", "revision": "HEAD" }""");
        var patch = await execute(tool, """{ "operation": "show", "revision": "HEAD", "paths": ["src/Price.cs"] }""");
        var comparison = await execute(tool, """{ "operation": "diff", "revision": "HEAD~1", "paths": ["src/Price.cs"] }""");
        var earlier = await execute(tool, """{ "operation": "blame", "paths": ["src/Price.cs"], "revision": "HEAD~1" }""");

        // The log of the file lists both commits, the newest first.
        log.Content.Should().Contain("fix(price): round up").And.Contain("feat(price): add the price");
        log.Content.IndexOf("fix(price): round up", StringComparison.Ordinal)
            .Should().BeLessThan(log.Content.IndexOf("feat(price): add the price", StringComparison.Ordinal));

        // The second line was written by the second commit, and the first version of the file knows only the first commit.
        var breaking = (await git("rev-parse", "--short=7", "HEAD")).Trim();
        blame.Content.Should().Contain(breaking).And.Contain("return 2;").And.NotContain("class Price");
        earlier.Content.Should().NotContain(breaking).And.Contain("return 1;");

        // A commit is summarized without paths and shown in full for a path.
        summary.Content.Should().Contain("fix(price): round up").And.Contain("src/Price.cs").And.NotContain("+    return 2;");
        patch.Content.Should().Contain("-    return 1;").And.Contain("+    return 2;");
        comparison.Content.Should().Contain("-    return 1;").And.Contain("+    return 2;");
    }

    [Fact]
    public async Task CreateBranch_Should_SwitchToANewBranch_AndKeepTheVerificationOfTheTask()
    {
        await createHistoryAsync();
        var session = new CodingSession();
        session.RecordBuild(true);
        session.RecordTests(true, 3);
        var tool = new ChangeTrackingTool(new GitTool(PathPolicy, commands, new StubApprovalService(approved: true), Root), session, Root, commands);

        var created = await execute(tool, """{ "operation": "create_branch", "branch": "fix/rounding" }""");
        var current = await execute(tool, """{ "operation": "branch" }""");
        var again = await tool.ExecuteAsync(
            CreateCall("git", """{ "operation": "create_branch", "branch": "fix/rounding" }"""),
            TestContext.Current.CancellationToken);

        created.Status.Should().Be(ToolStatus.Succeeded);
        current.Content.Should().Contain("fix/rounding");

        // A branch that exists is not created again; git reports it.
        again.Status.Should().Be(ToolStatus.Failed);

        // Creating a branch keeps the commit and the files, so nothing has to be verified again.
        session.Build.Should().Be(VerificationState.Passed);
        session.Tests.Should().Be(VerificationState.Passed);
        session.ChangedPaths.Should().BeEmpty();
    }

    private static async Task<ToolResult> execute(ITool tool, string json)
    {
        var result = await tool.ExecuteAsync(CreateCall("git", json), TestContext.Current.CancellationToken);

        result.Status.Should().Be(ToolStatus.Succeeded, result.Content);

        return result;
    }

    private async Task createHistoryAsync()
    {
        Directory.CreateDirectory(PathOf("src"));
        await git("init");
        await git("config", "user.email", "test@example.invalid");
        await git("config", "user.name", "Test");
        await File.WriteAllTextAsync(PathOf("src/Price.cs"), "class Price {\n    return 1;\n}\n", TestContext.Current.CancellationToken);
        await git("add", ".");
        await git("commit", "-m", "feat(price): add the price");
        await File.WriteAllTextAsync(PathOf("src/Price.cs"), "class Price {\n    return 2;\n}\n", TestContext.Current.CancellationToken);
        await git("commit", "-a", "-m", "fix(price): round up");
    }

    private async Task<string> git(params string[] arguments)
    {
        var result = await commands.RunAsync("git", arguments, Root, TestContext.Current.CancellationToken);

        result.ExitCode.Should().Be(0, result.Output);

        return result.Output;
    }
}
