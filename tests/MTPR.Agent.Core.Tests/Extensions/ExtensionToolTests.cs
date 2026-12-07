using MTPR.Agent.Core.Exceptions;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Tests.TestDoubles;
using MTPR.Agent.Core.Tools;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Extensions;

public sealed class ExtensionToolTests : UnitTest
{
    private const string toolName = "sample__work";

    private static readonly TimeSpan timeout = TimeSpan.FromMinutes(5);

    private static readonly ToolCall call = new("call-7", toolName, JsonTestData.Parse("""{ "value": 1 }"""));

    private readonly ManualTimeProvider time = new();

    [Fact]
    public async Task ExecuteAsync_Should_ReturnResultOfTool_ForTheCallOfTheAgent()
    {
        var inner = new DelegateTool(toolName, (_, _) => Task.FromResult(new ToolResult("another-id", ToolStatus.Succeeded, "done")));
        var tool = create(inner);

        var actual = await tool.ExecuteAsync(call, TestContext.Current.CancellationToken);

        actual.Should().Be(new ToolResult("call-7", ToolStatus.Succeeded, "done"));
        inner.Calls.Should().ContainSingle().Which.Should().BeSameAs(call);
    }

    [Fact]
    public void Definition_Should_BeTheDefinitionThatWasValidated()
    {
        var validated = new ToolDefinition(toolName, "Validated description", JsonTestData.Parse("""{ "type": "object" }"""));
        var tool = new ExtensionTool("sample", new StubTool("renamed_later"), validated, timeout, time);

        tool.Definition.Should().BeSameAs(validated);
    }

    [Fact]
    public async Task ExecuteAsync_Should_Fail_When_ToolReturnsNoResult()
    {
        var tool = create(new DelegateTool(toolName, (_, _) => Task.FromResult<ToolResult>(null!)));

        var actual = await tool.ExecuteAsync(call, TestContext.Current.CancellationToken);

        actual.Should().Be(new ToolResult("call-7", ToolStatus.Failed, "The tool 'sample__work' of the extension 'sample' returned no result."));
    }

    [Fact]
    public async Task ExecuteAsync_Should_Fail_When_ToolExceedsTimeLimit()
    {
        var started = new TaskCompletionSource();
        var never = new TaskCompletionSource<ToolResult>();
        var tool = create(new DelegateTool(toolName, (_, _) =>
        {
            started.SetResult();

            return never.Task;
        }));
        var execution = tool.ExecuteAsync(call, TestContext.Current.CancellationToken);
        await started.Task;

        time.Advance(timeout);

        var actual = await execution;

        actual.Should().Be(new ToolResult(
            "call-7",
            ToolStatus.Failed,
            "The tool 'sample__work' timed out: The extension did not respond within 300 seconds. Its work may still be running."));
    }

    [Fact]
    public async Task ExecuteAsync_Should_PassFailureOfToolOn_SoThatTheExecutorReportsIt()
    {
        var denied = create(new DelegateTool(toolName, (_, _) => throw new PolicyViolationException("outside the workspace")));
        var timedOut = create(new DelegateTool(toolName, (_, _) => throw new TimeoutException("the server did not answer")));

        var deny = () => denied.ExecuteAsync(call, TestContext.Current.CancellationToken);
        var timeOut = () => timedOut.ExecuteAsync(call, TestContext.Current.CancellationToken);

        await deny.Should().ThrowAsync<PolicyViolationException>().WithMessage("outside the workspace");
        await timeOut.Should().ThrowAsync<TimeoutException>().WithMessage("the server did not answer");
    }

    [Fact]
    public async Task ExecuteAsync_Should_Cancel_When_CallerCancels()
    {
        using var source = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var started = new TaskCompletionSource();
        var never = new TaskCompletionSource<ToolResult>();
        var tool = create(new DelegateTool(toolName, (_, _) =>
        {
            started.SetResult();

            return never.Task;
        }));
        var execution = tool.ExecuteAsync(call, source.Token);
        await started.Task;

        await source.CancelAsync();

        var act = () => execution;

        await act.Should().ThrowAsync<OperationCanceledException>();
    }

    [Fact]
    public async Task ExecuteAsync_Should_RejectCall_When_ToolWasReleased()
    {
        var inner = new DelegateTool(toolName, (toolCall, _) => Task.FromResult(new ToolResult(toolCall.Id, ToolStatus.Succeeded, "done")));
        var tool = create(inner);

        tool.Release();

        var actual = await tool.ExecuteAsync(call, TestContext.Current.CancellationToken);

        actual.Should().Be(new ToolResult("call-7", ToolStatus.Failed, "The extension 'sample' is no longer active."));
        inner.Calls.Should().BeEmpty();
        tool.Definition.Name.Should().Be(toolName);
    }

    private ExtensionTool create(DelegateTool inner) =>
        new("sample", inner, inner.Definition, timeout, time);
}
