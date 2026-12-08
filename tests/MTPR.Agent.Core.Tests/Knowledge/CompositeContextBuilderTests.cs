using MTPR.Agent.Core.Abstractions.Agents;
using MTPR.Agent.Core.Builders;
using MTPR.Agent.Core.Models.Agents;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Knowledge;

public sealed class CompositeContextBuilderTests : UnitTest
{
    private static readonly AgentTask task = new("task");

    [Fact]
    public async Task BuildAsync_Should_JoinTheContextOfEveryBuilderInOrder()
    {
        var composite = new CompositeContextBuilder([builderFor("Knowledge."), builderFor(string.Empty), builderFor("Extensions.")]);

        var actual = await composite.BuildAsync(task, TestContext.Current.CancellationToken);

        actual.Should().Be($"Knowledge.{Environment.NewLine}{Environment.NewLine}Extensions.");
    }

    [Fact]
    public async Task BuildAsync_Should_ReturnNothing_When_NoBuilderProvidesContext()
    {
        var composite = new CompositeContextBuilder([builderFor(string.Empty)]);

        var actual = await composite.BuildAsync(task, TestContext.Current.CancellationToken);

        actual.Should().BeEmpty();
    }

    [Fact]
    public async Task BuildAsync_Should_PassTheTaskAndTheTokenToEveryBuilder()
    {
        using var source = new CancellationTokenSource();
        var builder = builderFor("Context.");

        await new CompositeContextBuilder([builder]).BuildAsync(task, source.Token);

        await builder.Received(1).BuildAsync(task, source.Token);
    }

    [Fact]
    public async Task BuildAsync_Should_Throw_When_TaskIsNull()
    {
        var act = () => new CompositeContextBuilder([]).BuildAsync(null!, TestContext.Current.CancellationToken);

        await act.Should().ThrowAsync<ArgumentNullException>();
    }

    private static IContextBuilder builderFor(string context)
    {
        var builder = Substitute.For<IContextBuilder>();

        builder.BuildAsync(Arg.Any<IAgentTask>(), Arg.Any<CancellationToken>()).Returns(context);

        return builder;
    }
}
