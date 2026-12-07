using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Models.Agents;
using MTPR.Agent.Core.Models.Extensions;
using MTPR.Agent.Core.Options;
using MTPR.Agent.Core.Tests.TestDoubles;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Extensions;

public sealed class ExtensionManagerDeactivationTests : ExtensionManagerTestBase
{
    [Fact]
    public async Task DisposeAsync_Should_StopExtensionsInReverseOrder_AndReleaseTheirCode()
    {
        List<string> stopped = [];
        var (first, firstLoaded) = AddExtension("first", tools: [new StubTool("first__read")]);
        var (second, secondLoaded) = AddExtension("second", contextProviders: [new StubContextProvider(new ContextSection("Second", "content"))]);
        first.OnDeactivate = _ => record(stopped, "first");
        second.OnDeactivate = _ => record(stopped, "second");
        var manager = CreateManager(null, Discover("first"), Discover("second"));
        await manager.ActivateAsync(Services, TestContext.Current.CancellationToken);

        await manager.DisposeAsync();

        stopped.Should().Equal("second", "first");
        firstLoaded.DisposeCount.Should().Be(1);
        secondLoaded.DisposeCount.Should().Be(1);
        manager.Extensions.Should().BeEquivalentTo(
        [
            new ExtensionStatus("first", "1.0.0", Path.Combine(ExtensionsRoot, "first"), ExtensionState.Deactivated, "Deactivated.", ["first__read"]),
            new ExtensionStatus("second", "1.0.0", Path.Combine(ExtensionsRoot, "second"), ExtensionState.Deactivated, "Deactivated.", [])
        ]);
        EventsOf(AgentEventKind.ExtensionDeactivated).Should().Equal(
            "Extension 'second': Deactivated.",
            "Extension 'first': Deactivated.");
    }

    [Fact]
    public async Task DisposeAsync_Should_WithdrawContributionsOfExtensions()
    {
        var inner = new StubTool("sample__read");
        AddExtension("sample", tools: [inner], contextProviders: [new StubContextProvider(new ContextSection("Sample", "content"))]);
        var manager = CreateManager(null, Discover("sample"));
        await manager.ActivateAsync(Services, TestContext.Current.CancellationToken);
        var tool = manager.Tools.Should().ContainSingle().Which;

        await manager.DisposeAsync();

        // A registry that was built earlier still holds the tool. It now rejects calls instead of reaching the stopped extension.
        var result = await tool.ExecuteAsync(new("call-1", "sample__read", JsonTestData.Parse("{}")), TestContext.Current.CancellationToken);

        result.Should().Be(new ToolResult("call-1", ToolStatus.Failed, "The extension 'sample' is no longer active."));
        inner.ExecutionCount.Should().Be(0);
        manager.Tools.Should().BeEmpty();
        (await manager.GetContextAsync(new("task"), TestContext.Current.CancellationToken)).Should().BeEmpty();
    }

    [Fact]
    public async Task DisposeAsync_Should_ReleaseCode_AndReportError_When_ExtensionFailsToStop()
    {
        var (extension, loaded) = AddExtension("sample");
        var (other, otherLoaded) = AddExtension("other");
        extension.OnDeactivate = _ => throw new InvalidOperationException("The connection cannot be closed.");
        var manager = CreateManager(null, Discover("other"), Discover("sample"));
        await manager.ActivateAsync(Services, TestContext.Current.CancellationToken);

        await manager.DisposeAsync();

        loaded.DisposeCount.Should().Be(1);
        other.DeactivationCount.Should().Be(1);
        otherLoaded.DisposeCount.Should().Be(1);
        manager.Extensions.Select(status => (status.Id, status.State, status.Detail)).Should().Equal(
            ("other", ExtensionState.Deactivated, "Deactivated."),
            ("sample", ExtensionState.Deactivated, "Deactivated with an error: The connection cannot be closed."));
        EventsOf(AgentEventKind.ExtensionFailed).Should().Equal(
            "Extension 'sample': Deactivated with an error: The connection cannot be closed.");
        EventsOf(AgentEventKind.ExtensionDeactivated).Should().Equal("Extension 'other': Deactivated.");
    }

    [Fact]
    public async Task DisposeAsync_Should_ReleaseCode_When_ExtensionDoesNotStopInTime()
    {
        var stopping = new TaskCompletionSource();
        var never = new TaskCompletionSource();
        var (extension, loaded) = AddExtension("sample");
        extension.OnDeactivate = _ =>
        {
            stopping.SetResult();

            return never.Task;
        };
        var manager = CreateManager(null, Discover("sample"));
        await manager.ActivateAsync(Services, TestContext.Current.CancellationToken);
        var disposal = manager.DisposeAsync().AsTask();
        await stopping.Task;

        Time.Advance(ExtensionOptions.DefaultHookTimeout);
        await disposal;

        loaded.DisposeCount.Should().Be(1);
        manager.Extensions.Should().ContainSingle().Which.Detail.Should().Be(
            "Deactivated with an error: The extension did not respond within 30 seconds.");
    }

    [Fact]
    public async Task DisposeAsync_Should_ReportError_When_CodeCannotBeReleased()
    {
        var extension = new FakeExtension();
        Loader.Add("sample", new StubLoadedExtension(extension, new InvalidOperationException("The code cannot be released.")));
        var manager = CreateManager(null, Discover("sample"));
        await manager.ActivateAsync(Services, TestContext.Current.CancellationToken);

        await manager.DisposeAsync();

        extension.DeactivationCount.Should().Be(1);
        manager.Extensions.Should().ContainSingle().Which.Detail.Should().Be("Deactivated with an error: The code cannot be released.");
    }

    [Fact]
    public async Task DisposeAsync_Should_ReportFirstError_When_StoppingAndReleasingBothFail()
    {
        var extension = new FakeExtension { OnDeactivate = _ => throw new InvalidOperationException("The extension cannot stop.") };
        Loader.Add("sample", new StubLoadedExtension(extension, new InvalidOperationException("The code cannot be released.")));
        var manager = CreateManager(null, Discover("sample"));
        await manager.ActivateAsync(Services, TestContext.Current.CancellationToken);

        await manager.DisposeAsync();

        manager.Extensions.Should().ContainSingle().Which.Detail.Should().Be("Deactivated with an error: The extension cannot stop.");
    }

    [Fact]
    public async Task DisposeAsync_Should_StopEveryExtensionOnce_When_CalledTwice()
    {
        var (extension, loaded) = AddExtension("sample");
        var manager = CreateManager(null, Discover("sample"));
        await manager.ActivateAsync(Services, TestContext.Current.CancellationToken);

        await manager.DisposeAsync();
        await manager.DisposeAsync();

        extension.DeactivationCount.Should().Be(1);
        loaded.DisposeCount.Should().Be(1);
        EventsOf(AgentEventKind.ExtensionDeactivated).Should().ContainSingle();
    }

    [Fact]
    public async Task DisposeAsync_Should_LeaveExtensionsThatNeverStartedAlone()
    {
        AddExtension("disabled");
        Loader.Add("broken", new StubLoadedExtension(new FakeExtension { OnActivate = (_, _) => throw new InvalidOperationException("boom") }));
        var options = CreateOptions("""{ "extensions": { "disabled": { "enabled": false } } }""");
        var manager = CreateManager(options, Discover("disabled"), Discover("broken"));
        await manager.ActivateAsync(Services, TestContext.Current.CancellationToken);

        await manager.DisposeAsync();

        manager.Extensions.Select(status => status.State).Should().Equal(ExtensionState.Disabled, ExtensionState.Failed);
        EventsOf(AgentEventKind.ExtensionDeactivated).Should().BeEmpty();
    }

    private static Task record(List<string> stopped, string id)
    {
        stopped.Add(id);

        return Task.CompletedTask;
    }
}
