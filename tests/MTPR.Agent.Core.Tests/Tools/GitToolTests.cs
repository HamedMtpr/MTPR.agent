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

        runner.Arguments.Should().Equal("add", "--", Path.Combine("src", "a.cs"));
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
}
