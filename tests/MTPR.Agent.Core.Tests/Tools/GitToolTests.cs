using MTPR.Agent.Core.Exceptions;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Tests.TestDoubles;
using MTPR.Agent.Core.Tools;

namespace MTPR.Agent.Core.Tests.Tools;

public sealed class GitToolTests : WorkspaceTestBase
{
    [Fact]
    public async Task ExecuteAsync_Should_RejectCommit_When_StatusPreviewFails()
    {
        var runner = new StubCommandRunner(exitCode: 1, output: "not a repository");
        var approval = new StubApprovalService(true);
        var tool = new GitTool(PathPolicy, runner, approval, Root);

        var result = await tool.ExecuteAsync(
            CreateCall("git", """{ "operation": "commit", "message": "feat(git): add feature" }"""),
            TestContext.Current.CancellationToken);

        result.Status.Should().Be(ToolStatus.Failed);
        result.Content.Should().Contain("not a repository");
        runner.RunCount.Should().Be(1);
        approval.RequestCount.Should().Be(0);
    }

    [Fact]
    public async Task ExecuteAsync_Should_RunWithoutApproval_When_OperationIsReadOnly()
    {
        var runner = new StubCommandRunner(output: "clean");
        var approval = new StubApprovalService(false);
        var tool = new GitTool(PathPolicy, runner, approval, Root);

        var actual = await tool.ExecuteAsync(
            CreateCall("git", """{ "operation": "status" }"""),
            TestContext.Current.CancellationToken);

        actual.Status.Should().Be(ToolStatus.Succeeded);
        runner.FileName.Should().Be("git");
        runner.Arguments.Should().Equal("status");
        approval.RequestCount.Should().Be(0);
    }

    [Fact]
    public async Task ExecuteAsync_Should_LimitEntries_When_OperationIsLog()
    {
        var runner = new StubCommandRunner();
        var tool = new GitTool(PathPolicy, runner, new StubApprovalService(true), Root);

        await tool.ExecuteAsync(CreateCall("git", """{ "operation": "log" }"""), TestContext.Current.CancellationToken);

        runner.Arguments.Should().Equal("log", "--oneline", "-n", "20");
    }

    [Fact]
    public async Task ExecuteAsync_Should_ShowCurrentBranch_When_OperationIsBranch()
    {
        var runner = new StubCommandRunner();
        var approval = new StubApprovalService(false);
        var tool = new GitTool(PathPolicy, runner, approval, Root);

        var actual = await tool.ExecuteAsync(
            CreateCall("git", """{ "operation": "branch" }"""),
            TestContext.Current.CancellationToken);

        actual.Status.Should().Be(ToolStatus.Succeeded);
        runner.Arguments.Should().Equal("branch", "--show-current");
        approval.RequestCount.Should().Be(0);
    }

    [Fact]
    public async Task ExecuteAsync_Should_ShowDiffStat_When_OperationIsSummary()
    {
        var runner = new StubCommandRunner();
        var approval = new StubApprovalService(false);
        var tool = new GitTool(PathPolicy, runner, approval, Root);

        var actual = await tool.ExecuteAsync(
            CreateCall("git", """{ "operation": "summary" }"""),
            TestContext.Current.CancellationToken);

        actual.Status.Should().Be(ToolStatus.Succeeded);
        runner.Arguments.Should().Equal("status", "--short");
        approval.RequestCount.Should().Be(0);
    }

    [Fact]
    public async Task ExecuteAsync_Should_PassRelativePaths_When_PathsAreGiven()
    {
        var runner = new StubCommandRunner();
        var tool = new GitTool(PathPolicy, runner, new StubApprovalService(true), Root);
        var call = CreateCall(
            "git",
            """
            {
              "operation": "add",
              "paths": ["src/a.cs"]
            }
            """);

        await tool.ExecuteAsync(call, TestContext.Current.CancellationToken);

        runner.Arguments.Should().Equal("add", "--", "src/a.cs");
    }

    /// <summary>
    /// Git compares the names of files letter by letter. Where the file system finds the file in another case too, Git is told to do the same.
    /// Only a blame takes no pattern.
    /// </summary>
    [Theory]
    [InlineData("add", true)]
    [InlineData("diff", true)]
    [InlineData("log", true)]
    [InlineData("show", true)]
    [InlineData("blame", false)]
    public async Task ExecuteAsync_Should_TellGitToIgnoreTheCase_When_TheFileSystemDoes(string operation, bool takesAPattern)
    {
        Directory.CreateDirectory(PathOf("src"));
        await File.WriteAllTextAsync(PathOf("src/App.cs"), "class App;", TestContext.Current.CancellationToken);
        var isFound = File.Exists(PathOf("SRC/app.cs"));
        var runner = new StubCommandRunner();
        var tool = new GitTool(PathPolicy, runner, new StubApprovalService(true), Root);

        await tool.ExecuteAsync(
            CreateCall("git", $$"""{ "operation": "{{operation}}", "revision": "HEAD", "paths": ["SRC/app.cs"] }"""),
            TestContext.Current.CancellationToken);

        runner.Arguments[^1].Should().Be(isFound && takesAPattern ? ":(icase)SRC/app.cs" : "SRC/app.cs");
    }

    [Theory]
    [InlineData("src/App.cs", "src/App.cs")]
    [InlineData("SRC/app.cs", ":(icase)SRC/app.cs")]
    public void PatternFor_Should_IgnoreTheCase_OnlyWhereTheFileSystemKeepsTheNameInAnotherOne(string written, string expected)
    {
        GitTool.PatternFor(written, "src/App.cs").Should().Be(expected);
    }

    [Fact]
    public async Task ExecuteAsync_Should_Commit_When_Approved()
    {
        var runner = new StubCommandRunner();
        var approval = new StubApprovalService(true);
        var tool = new GitTool(PathPolicy, runner, approval, Root);
        var call = CreateCall(
            "git",
            """
            {
              "operation": "commit",
              "message": "feat(git): add feature"
            }
            """);

        await tool.ExecuteAsync(call, TestContext.Current.CancellationToken);

        runner.Arguments.Should().Equal("commit", "-m", "feat(git): add feature");
        approval.RequestCount.Should().Be(1);
    }

    [Fact]
    public async Task ExecuteAsync_Should_Fail_When_CommitMessageHasInvalidFormat()
    {
        var runner = new StubCommandRunner();
        var approval = new StubApprovalService(true);
        var tool = new GitTool(PathPolicy, runner, approval, Root);
        var call = CreateCall(
            "git",
            """
            {
              "operation": "commit",
              "message": "Add feature"
            }
            """);

        var actual = await tool.ExecuteAsync(call, TestContext.Current.CancellationToken);

        actual.Status.Should().Be(ToolStatus.Failed);
        runner.RunCount.Should().Be(0);
        approval.RequestCount.Should().Be(0);
    }

    [Fact]
    public async Task ExecuteAsync_Should_StageAll_When_CommitAllIsTrue()
    {
        var runner = new StubCommandRunner();
        var approval = new StubApprovalService(true);
        var tool = new GitTool(PathPolicy, runner, approval, Root);
        var call = CreateCall(
            "git",
            """
            {
              "operation": "commit",
              "message": "feat(git): stage all",
              "all": true
            }
            """);

        await tool.ExecuteAsync(call, TestContext.Current.CancellationToken);

        runner.Arguments.Should().Equal("commit", "-a", "-m", "feat(git): stage all");
        approval.RequestCount.Should().Be(1);
    }

    [Fact]
    public async Task ExecuteAsync_Should_NotStageAll_When_CommitAllIsFalse()
    {
        var runner = new StubCommandRunner();
        var tool = new GitTool(PathPolicy, runner, new StubApprovalService(true), Root);
        var call = CreateCall(
            "git",
            """
            {
              "operation": "commit",
              "message": "feat(git): keep index",
              "all": false
            }
            """);

        await tool.ExecuteAsync(call, TestContext.Current.CancellationToken);

        runner.Arguments.Should().Equal("commit", "-m", "feat(git): keep index");
    }

    [Fact]
    public async Task ExecuteAsync_Should_NotRun_When_ChangeIsDenied()
    {
        var runner = new StubCommandRunner();
        var tool = new GitTool(PathPolicy, runner, new StubApprovalService(false), Root);

        var actual = await tool.ExecuteAsync(
            CreateCall("git", """{ "operation": "add" }"""),
            TestContext.Current.CancellationToken);

        actual.Status.Should().Be(ToolStatus.Denied);
        runner.RunCount.Should().Be(0);
    }

    [Fact]
    public async Task ExecuteAsync_Should_Throw_When_PathIsOutsideWorkspace()
    {
        var tool = new GitTool(PathPolicy, new StubCommandRunner(), new StubApprovalService(true), Root);
        var call = CreateCall(
            "git",
            """
            {
              "operation": "diff",
              "paths": ["../outside.txt"]
            }
            """);

        var act = () => tool.ExecuteAsync(call, TestContext.Current.CancellationToken);

        await act.Should().ThrowAsync<PolicyViolationException>();
    }

    [Theory]
    [InlineData("""{ "operation": "diff", "revision": "main..HEAD" }""", "diff main..HEAD")]
    [InlineData("""{ "operation": "diff", "revision": "HEAD~2", "paths": ["src/a.cs"] }""", "diff HEAD~2 -- src/a.cs")]
    [InlineData("""{ "operation": "log", "revision": "v1.0..HEAD", "paths": ["src"] }""", "log --oneline -n 20 v1.0..HEAD -- src")]
    [InlineData("""{ "operation": "show", "revision": "abc1234" }""", "show --no-color --stat abc1234")]
    [InlineData("""{ "operation": "show", "revision": "HEAD^", "paths": ["src/a.cs"] }""", "show --no-color HEAD^ -- src/a.cs")]
    [InlineData("""{ "operation": "blame", "paths": ["src/a.cs"] }""", "blame -- src/a.cs")]
    [InlineData("""{ "operation": "blame", "paths": ["src/a.cs"], "lines": "10,40", "revision": "HEAD~1" }""", "blame -L 10,40 HEAD~1 -- src/a.cs")]
    [InlineData("""{ "operation": "status", "revision": "HEAD" }""", "status")]
    [InlineData("""{ "operation": "branch", "paths": ["src"] }""", "branch --show-current")]
    [InlineData("""{ "operation": "summary", "paths": ["src"] }""", "status --short")]
    public async Task ExecuteAsync_Should_ReadTheHistory_WithoutApproval(string json, string expected)
    {
        var runner = new StubCommandRunner(output: "history");
        var approval = new StubApprovalService(false);
        var tool = new GitTool(PathPolicy, runner, approval, Root);

        var actual = await tool.ExecuteAsync(CreateCall("git", json), TestContext.Current.CancellationToken);

        actual.Status.Should().Be(ToolStatus.Succeeded);
        string.Join(' ', runner.Arguments).Replace('\\', '/').Should().Be(expected);
        approval.RequestCount.Should().Be(0);
    }

    [Theory]
    [InlineData("""{ "operation": "diff", "revision": "--output=stolen.txt" }""", "A revision is a commit, a branch, a tag or a range of them, such as 'HEAD~2' or 'main..HEAD'.")]
    [InlineData("""{ "operation": "log", "revision": "HEAD; rm" }""", "A revision is a commit, a branch, a tag or a range of them, such as 'HEAD~2' or 'main..HEAD'.")]
    [InlineData("""{ "operation": "show" }""", "The 'show' operation needs a 'revision'.")]
    [InlineData("""{ "operation": "blame" }""", "The 'blame' operation needs exactly one path.")]
    [InlineData("""{ "operation": "blame", "paths": ["a.cs", "b.cs"] }""", "The 'blame' operation needs exactly one path.")]
    [InlineData("""{ "operation": "blame", "paths": ["a.cs"], "lines": "10" }""", "The 'lines' of a blame are the first and the last line, such as '10,40'.")]
    [InlineData("""{ "operation": "blame", "paths": ["a.cs"], "lines": "0,-5" }""", "The 'lines' of a blame are the first and the last line, such as '10,40'.")]
    public async Task ExecuteAsync_Should_Fail_WithoutRunningGit_When_ArgumentsOfAHistoryOperationAreInvalid(string json, string expected)
    {
        var runner = new StubCommandRunner();
        var tool = new GitTool(PathPolicy, runner, new StubApprovalService(true), Root);

        var actual = await tool.ExecuteAsync(CreateCall("git", json), TestContext.Current.CancellationToken);

        actual.Should().Be(new ToolResult("call-1", ToolStatus.Failed, expected));
        runner.RunCount.Should().Be(0);
    }

    [Fact]
    public async Task ExecuteAsync_Should_CreateABranchAndSwitchToIt_When_Approved()
    {
        var runner = new StubCommandRunner(output: "Switched to a new branch 'fix/rounding-2'");
        var approval = new RecordingApprovalService();
        var tool = new GitTool(PathPolicy, runner, approval, Root);

        var actual = await tool.ExecuteAsync(
            CreateCall("git", """{ "operation": "create_branch", "branch": "fix/rounding-2", "paths": ["ignored.cs"] }"""),
            TestContext.Current.CancellationToken);

        actual.Status.Should().Be(ToolStatus.Succeeded);
        runner.Arguments.Should().Equal("switch", "-c", "fix/rounding-2");
        approval.Requests.Should().Equal(("git", "Create the branch 'fix/rounding-2' and switch to it."));
    }

    [Fact]
    public async Task ExecuteAsync_Should_NotCreateABranch_When_Denied()
    {
        var runner = new StubCommandRunner();
        var tool = new GitTool(PathPolicy, runner, new StubApprovalService(false), Root);

        var actual = await tool.ExecuteAsync(
            CreateCall("git", """{ "operation": "create_branch", "branch": "feature" }"""),
            TestContext.Current.CancellationToken);

        actual.Should().Be(new ToolResult("call-1", ToolStatus.Denied, "The user denied 'git create_branch'."));
        runner.RunCount.Should().Be(0);
    }

    [Theory]
    [InlineData("""{ "operation": "create_branch" }""")]
    [InlineData("""{ "operation": "create_branch", "branch": "" }""")]
    [InlineData("""{ "operation": "create_branch", "branch": "-D" }""")]
    [InlineData("""{ "operation": "create_branch", "branch": "a..b" }""")]
    [InlineData("""{ "operation": "create_branch", "branch": "with space" }""")]
    public async Task ExecuteAsync_Should_Fail_WithoutAsking_When_BranchNameIsInvalid(string json)
    {
        var runner = new StubCommandRunner();
        var approval = new StubApprovalService(true);
        var tool = new GitTool(PathPolicy, runner, approval, Root);

        var actual = await tool.ExecuteAsync(CreateCall("git", json), TestContext.Current.CancellationToken);

        actual.Status.Should().Be(ToolStatus.Failed);
        actual.Content.Should().StartWith("The 'create_branch' operation needs a 'branch'");
        runner.RunCount.Should().Be(0);
        approval.RequestCount.Should().Be(0);
    }

    [Fact]
    public void WorkspacePreservingOperations_Should_BeTheReadOnlyOperationsAndTheCreationOfABranch()
    {
        GitTool.ReadOnlyOperations.Should().Equal("status", "diff", "log", "show", "blame", "branch", "summary");
        GitTool.WorkspacePreservingOperations.Should().Equal("status", "diff", "log", "show", "blame", "branch", "summary", "create_branch");
    }
}
