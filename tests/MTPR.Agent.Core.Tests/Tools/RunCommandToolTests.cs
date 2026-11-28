using MTPR.Agent.Core.Exceptions;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Policies;
using MTPR.Agent.Core.Tests.TestDoubles;
using MTPR.Agent.Core.Tools;

namespace MTPR.Agent.Core.Tests.Tools;

public sealed class RunCommandToolTests : WorkspaceTestBase
{
    private const string Arguments =
        """
        {
          "command": "dotnet --version"
        }
        """;

    private readonly CommandAllowListPolicy _policy = new(["dotnet"]);

    [Fact]
    public async Task ExecuteAsync_Should_RunCommand_When_Approved()
    {
        var runner = new StubCommandRunner(output: "10.0");
        var tool = new RunCommandTool(_policy, runner, new StubApprovalService(true), Root);

        var actual = await tool.ExecuteAsync(CreateCall("run_command", Arguments), TestContext.Current.CancellationToken);

        actual.Status.Should().Be(ToolStatus.Succeeded);
        actual.Content.Should().Contain("10.0");
        runner.FileName.Should().Be("dotnet");
        runner.Arguments.Should().Equal("--version");
    }

    [Fact]
    public async Task ExecuteAsync_Should_ReturnFailed_When_ExitCodeIsNotZero()
    {
        var tool = new RunCommandTool(_policy, new StubCommandRunner(exitCode: 1), new StubApprovalService(true), Root);

        var actual = await tool.ExecuteAsync(CreateCall("run_command", Arguments), TestContext.Current.CancellationToken);

        actual.Status.Should().Be(ToolStatus.Failed);
    }

    [Fact]
    public async Task ExecuteAsync_Should_NotRun_When_Denied()
    {
        var runner = new StubCommandRunner();
        var tool = new RunCommandTool(_policy, runner, new StubApprovalService(false), Root);

        var actual = await tool.ExecuteAsync(CreateCall("run_command", Arguments), TestContext.Current.CancellationToken);

        actual.Status.Should().Be(ToolStatus.Denied);
        runner.RunCount.Should().Be(0);
    }

    [Fact]
    public async Task ExecuteAsync_Should_Throw_When_CommandIsNotAllowed()
    {
        var approval = new StubApprovalService(true);
        var tool = new RunCommandTool(_policy, new StubCommandRunner(), approval, Root);
        var call = CreateCall("run_command", """{ "command": "rm -rf /" }""");

        var act = () => tool.ExecuteAsync(call, TestContext.Current.CancellationToken);

        await act.Should().ThrowAsync<PolicyViolationException>();
        approval.RequestCount.Should().Be(0);
    }
}
