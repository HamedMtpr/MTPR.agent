using System.Text.Json;
using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Models.Extensions;
using MTPR.Agent.Core.Options;
using MTPR.Agent.Core.Tests.TestDoubles;
using MTPR.Agent.Core.Tools;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Extensions;

public sealed class ExtensionManagerContributionTests : ExtensionManagerTestBase
{
    [Fact]
    public async Task ActivateAsync_Should_AcceptExtensionWithoutContributions()
    {
        await using var manager = await ActivateAsync((_, _) => Task.FromResult(ExtensionContributions.None));

        var status = manager.Extensions.Should().ContainSingle().Which;

        status.State.Should().Be(ExtensionState.Active);
        status.Detail.Should().Be("Activated with 0 tool(s) and 0 context provider(s).");
        manager.Tools.Should().BeEmpty();
    }

    [Fact]
    public async Task ActivateAsync_Should_GuardEveryToolOfExtension()
    {
        var tool = new StubTool("sample__read");
        await using var manager = await ActivateAsync((_, _) => Task.FromResult(new ExtensionContributions([tool], [])));

        var guarded = manager.Tools.Should().ContainSingle().Which;
        var result = await guarded.ExecuteAsync(new("call-1", "sample__read", JsonTestData.Parse("{}")), TestContext.Current.CancellationToken);

        guarded.Should().BeOfType<ExtensionTool>();
        result.Should().Be(new ToolResult("call-1", ToolStatus.Succeeded, "sample__read"));
        tool.ExecutionCount.Should().Be(1);
    }

    [Fact]
    public async Task ActivateAsync_Should_KeepDefinitionOfTool_AsItWasWhenExtensionStarted()
    {
        var document = JsonDocument.Parse("""{ "type": "object", "required": ["name"] }""");
        var tool = Substitute.For<ITool>();
        tool.Definition.Returns(new ToolDefinition("sample__greet", null!, document.RootElement));
        await using var manager = await ActivateAsync((_, _) => Task.FromResult(new ExtensionContributions([tool], [])));

        // After it started, the extension changes its definition and releases the document of its schema.
        tool.Definition.Returns(new ToolDefinition("sample__other", "changed", default));
        document.Dispose();

        var actual = manager.Tools.Should().ContainSingle().Which.Definition;

        actual.Name.Should().Be("sample__greet");
        actual.Description.Should().BeEmpty();
        actual.ParametersSchema.GetRawText().Should().Be("""{ "type": "object", "required": ["name"] }""");
    }

    [Fact]
    public async Task ActivateAsync_Should_ListToolsThatChangeTheWorkspace()
    {
        await using var manager = await ActivateAsync((_, _) => Task.FromResult(new ExtensionContributions(
            [new StubTool("sample__read"), new WorkspaceChangingStubTool("sample__write"), new WorkspaceChangingStubTool("sample__delete")],
            [])));

        manager.WorkspaceChangingTools.Should().BeEquivalentTo("sample__write", "sample__delete");
    }

    [Fact]
    public async Task ActivateAsync_Should_RejectExtension_When_ItReturnsNoContributions()
    {
        await assertRejectedAsync(() => null, "The extension returned no contributions.");
    }

    [Fact]
    public async Task ActivateAsync_Should_RejectExtension_When_ItReturnsNoToolList()
    {
        await assertRejectedAsync(() => new(null!, []), "The extension returned no contributions.");
    }

    [Fact]
    public async Task ActivateAsync_Should_RejectExtension_When_ItReturnsNoContextProviderList()
    {
        await assertRejectedAsync(() => new([], null!), "The extension returned no contributions.");
    }

    [Fact]
    public async Task ActivateAsync_Should_RejectExtension_When_ToolIsMissing()
    {
        await assertRejectedAsync(() => new([null!], []), "The extension returned a tool without a definition.");
    }

    [Fact]
    public async Task ActivateAsync_Should_RejectExtension_When_ToolHasNoDefinition()
    {
        var tool = Substitute.For<ITool>();
        tool.Definition.Returns((ToolDefinition)null!);

        await assertRejectedAsync(() => new([tool], []), "The extension returned a tool without a definition.");
    }

    [Theory]
    [InlineData("greet")]
    [InlineData("read_file")]
    [InlineData("other__greet")]
    [InlineData("sample__Greet")]
    [InlineData("sample_greet")]
    public async Task ActivateAsync_Should_RejectExtension_When_ToolIsOutsideItsNamespace(string name)
    {
        await assertRejectedAsync(() => new([new StubTool(name)], []), invalidName(name));
    }

    [Fact]
    public async Task ActivateAsync_Should_RejectExtension_When_ToolHasNoName()
    {
        var tool = Substitute.For<ITool>();
        tool.Definition.Returns(new ToolDefinition(null!, "description", JsonTestData.Parse("{}")));

        await assertRejectedAsync(() => new([tool], []), invalidName(string.Empty));
    }

    [Fact]
    public async Task ActivateAsync_Should_RejectExtension_When_ToolIsContributedTwice()
    {
        await assertRejectedAsync(
            () => new([new StubTool("sample__greet"), new StubTool("sample__greet")], []),
            "The tool 'sample__greet' is contributed more than once.");
    }

    [Theory]
    [InlineData("true")]
    [InlineData("[]")]
    [InlineData("\"object\"")]
    public async Task ActivateAsync_Should_RejectExtension_When_SchemaOfToolIsNotAnObject(string schema)
    {
        await assertRejectedAsync(
            () => new([new StubTool("sample__greet", schema)], []),
            "The parameters schema of the tool 'sample__greet' must be a JSON object.");
    }

    [Fact]
    public async Task ActivateAsync_Should_RejectExtension_When_ToolHasNoSchema()
    {
        var tool = Substitute.For<ITool>();
        tool.Definition.Returns(new ToolDefinition("sample__greet", "description", default));

        await assertRejectedAsync(() => new([tool], []), "The parameters schema of the tool 'sample__greet' must be a JSON object.");
    }

    [Fact]
    public async Task ActivateAsync_Should_RejectExtension_When_SchemaOfToolIsNotSupported()
    {
        await assertRejectedAsync(
            () => new([new StubTool("sample__greet", """{ "type": "text" }""")], []),
            "The parameters schema of the tool 'sample__greet' is not supported: Unsupported schema type 'text'.");
    }

    [Fact]
    public async Task ActivateAsync_Should_RejectExtension_When_ContextProviderIsMissing()
    {
        await assertRejectedAsync(
            () => new([new StubTool("sample__greet")], [new StubContextProvider(), null!]),
            "The extension returned a context provider that is null.");
    }

    [Fact]
    public async Task ActivateAsync_Should_RejectExtension_When_ItsContributionsCannotBeReadInTime()
    {
        using var release = new ManualResetEventSlim();
        var reading = new TaskCompletionSource();
        var returned = new TaskCompletionSource();
        var tool = Substitute.For<ITool>();
        tool.Definition.Returns(_ =>
        {
            reading.SetResult();
            release.Wait(CancellationToken.None);
            returned.SetResult();

            return new StubTool("sample__greet").Definition;
        });
        var extension = new FakeExtension { OnActivate = (_, _) => Task.FromResult(new ExtensionContributions([tool], [])) };
        var loaded = new StubLoadedExtension(extension);
        Loader.Add("sample", loaded);
        await using var manager = CreateManager(null, Discover("sample"));
        var activation = manager.ActivateAsync(Services, TestContext.Current.CancellationToken);
        await reading.Task;

        Time.Advance(ExtensionOptions.DefaultHookTimeout);
        await activation;

        // Reading the definition of a tool runs code of the extension, so it is subject to the time limit as well.
        manager.Extensions.Should().ContainSingle().Which.Detail.Should().Be(
            "The extension failed to start: The extension did not respond within 30 seconds.");
        manager.Tools.Should().BeEmpty();
        extension.DeactivationCount.Should().Be(1);
        loaded.DisposeCount.Should().Be(1);
        release.Set();
        await returned.Task;
    }

    [Fact]
    public async Task ActivateAsync_Should_ReportRejection_When_StoppingTheRejectedExtensionFailsToo()
    {
        var extension = new FakeExtension
        {
            OnActivate = (_, _) => Task.FromResult(new ExtensionContributions([new StubTool("greet")], [])),
            OnDeactivate = _ => throw new InvalidOperationException("The extension cannot stop.")
        };
        var loaded = new StubLoadedExtension(extension, new InvalidOperationException("The code cannot be released."));
        Loader.Add("sample", loaded);
        await using var manager = CreateManager(null, Discover("sample"));

        await manager.ActivateAsync(Services, TestContext.Current.CancellationToken);

        manager.Extensions.Should().ContainSingle().Which.Detail.Should().StartWith("The tool name 'greet' is not valid.");
        extension.DeactivationCount.Should().Be(1);
        loaded.DisposeCount.Should().Be(1);
    }

    private static string invalidName(string name) =>
        $"The tool name '{name}' is not valid. Tool names of this extension start with 'sample__', followed by lower-case words that are separated by single underscores, and have at most 64 characters.";

    private async Task assertRejectedAsync(Func<ExtensionContributions?> contribute, string expected)
    {
        var extension = new FakeExtension { OnActivate = (_, _) => Task.FromResult(contribute()!) };
        var loaded = new StubLoadedExtension(extension);
        Loader.Add("sample", loaded);
        await using var manager = CreateManager(null, Discover("sample"));

        await manager.ActivateAsync(Services, TestContext.Current.CancellationToken);

        var status = manager.Extensions.Should().ContainSingle().Which;

        status.State.Should().Be(ExtensionState.Failed);
        status.Detail.Should().Be(expected);
        status.Tools.Should().BeEmpty();
        manager.Tools.Should().BeEmpty();
        manager.WorkspaceChangingTools.Should().BeEmpty();

        // The extension was started, so it is stopped before its code is released.
        extension.DeactivationCount.Should().Be(1);
        loaded.DisposeCount.Should().Be(1);
    }
}
