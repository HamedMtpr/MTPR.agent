using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Abstractions.Agents;
using MTPR.Agent.Core.Knowledge;
using MTPR.Agent.Core.Tests.TestDoubles;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Knowledge;

public sealed class WorkspaceKnowledgeTests : UnitTest
{
    [Fact]
    public void Constructor_Should_KeepItsParts()
    {
        ITool[] tools = [new StubTool("find_symbols")];
        var contextBuilder = Substitute.For<IContextBuilder>();
        var journal = Substitute.For<IRunJournal>();

        var actual = new WorkspaceKnowledge(tools, contextBuilder, journal);

        actual.Tools.Should().BeSameAs(tools);
        actual.ContextBuilder.Should().BeSameAs(contextBuilder);
        actual.RunJournal.Should().BeSameAs(journal);
    }

    [Fact]
    public void Constructor_Should_AcceptKnowledgeWithoutJournal()
    {
        var actual = new WorkspaceKnowledge([], Substitute.For<IContextBuilder>(), runJournal: null);

        actual.Tools.Should().BeEmpty();
        actual.RunJournal.Should().BeNull();
    }

    [Fact]
    public void Constructor_Should_Throw_When_ToolsAreNull()
    {
        var act = () => new WorkspaceKnowledge(null!, Substitute.For<IContextBuilder>(), null);

        act.Should().Throw<ArgumentNullException>().WithParameterName("tools");
    }

    [Fact]
    public void Constructor_Should_Throw_When_ContextBuilderIsNull()
    {
        var act = () => new WorkspaceKnowledge([], null!, null);

        act.Should().Throw<ArgumentNullException>().WithParameterName("contextBuilder");
    }
}
