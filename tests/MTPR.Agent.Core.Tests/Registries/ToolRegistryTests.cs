using MTPR.Agent.Core.Registries;
using MTPR.Agent.Core.Tests.TestDoubles;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Registries;

public sealed class ToolRegistryTests : UnitTest
{
    [Fact]
    public void Find_Should_ReturnRegisteredTool()
    {
        var tool = new StubTool("file_read");
        var registry = new ToolRegistry([tool]);

        var actual = registry.Find("file_read");

        actual.Should().BeSameAs(tool);
    }

    [Fact]
    public void Find_Should_ReturnNull_WhenNameIsUnknown()
    {
        var registry = new ToolRegistry([new StubTool("file_read")]);

        var actual = registry.Find("file_write");

        actual.Should().BeNull();
    }

    [Fact]
    public void Find_Should_BeCaseSensitive()
    {
        var registry = new ToolRegistry([new StubTool("file_read")]);

        var actual = registry.Find("FILE_READ");

        actual.Should().BeNull();
    }

    [Fact]
    public void Constructor_Should_Throw_WhenNamesAreDuplicated()
    {
        var act = () => new ToolRegistry([new StubTool("file_read"), new StubTool("file_read")]);

        act.Should().Throw<ArgumentException>().WithMessage("*file_read*");
    }

    [Fact]
    public void Definitions_Should_ContainDefinitionOfEachTool()
    {
        var registry = new ToolRegistry([new StubTool("file_read"), new StubTool("git_status")]);

        var actual = registry.Definitions.Select(definition => definition.Name);

        actual.Should().BeEquivalentTo(["file_read", "git_status"]);
    }

    [Fact]
    public void Constructor_Should_AcceptACompositeTool_WhoseStepsAreRegistered()
    {
        var composite = new StubCompositeTool("verify", "build", "test");

        var registry = new ToolRegistry([composite, new StubTool("build"), new StubTool("test")]);

        registry.Find("verify").Should().BeSameAs(composite);
    }

    [Fact]
    public void Constructor_Should_Throw_WhenACompositeToolRunsAToolThatIsNotRegistered()
    {
        var act = () => new ToolRegistry([new StubCompositeTool("verify", "build", "test"), new StubTool("build")]);

        act.Should().Throw<ArgumentException>()
            .WithMessage("The composite tool 'verify' runs 'test', which is not a registered tool that runs by itself.*");
    }

    [Fact]
    public void Constructor_Should_Throw_WhenACompositeToolRunsAnotherCompositeTool()
    {
        // One level of steps keeps the parent and its children apart in the audit log, which counts every step once.
        var act = () => new ToolRegistry([new StubCompositeTool("verify", "build", "inner"), new StubTool("build"), new StubCompositeTool("inner", "build")]);

        act.Should().Throw<ArgumentException>().WithMessage("The composite tool 'verify' runs 'inner'*");
    }
}
