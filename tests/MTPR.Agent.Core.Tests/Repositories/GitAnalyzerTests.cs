using Mtpr.TestUtilities;
using MTPR.Agent.Core.Analyzers;
using MTPR.Agent.Core.Tests.TestDoubles;

namespace MTPR.Agent.Core.Tests.Repositories;

public sealed class GitAnalyzerTests : UnitTest
{
    [Fact]
    public async Task AnalyzeAsync_Should_ReportFailedStatus()
    {
        var runner = new SequenceCommandRunner(new(0, "main"), new(1, "status unavailable"));

        var action = () => new GitAnalyzer(runner).AnalyzeAsync("/repo", TestContext.Current.CancellationToken);

        await action.Should().ThrowAsync<InvalidOperationException>().WithMessage("*status unavailable*");
    }

    [Fact]
    public async Task AnalyzeAsync_Should_ReadState_When_GitSucceeds()
    {
        var runner = new StubCommandRunner(output: "main\nsecond");

        var actual = await new GitAnalyzer(runner).AnalyzeAsync("/repo", TestContext.Current.CancellationToken);

        actual.IsRepository.Should().BeTrue();
        actual.IsClean.Should().BeFalse();
        actual.RecentCommits.Should().Equal("main", "second");
        runner.RunCount.Should().Be(3);
    }

    [Fact]
    public async Task AnalyzeAsync_Should_ReturnNoCommits_When_LogFails()
    {
        var runner = new SequenceCommandRunner(new(0, "main"), new(0, ""), new(1, ""));

        var actual = await new GitAnalyzer(runner).AnalyzeAsync("/repo", TestContext.Current.CancellationToken);

        actual.IsRepository.Should().BeTrue();
        actual.RecentCommits.Should().BeEmpty();
    }

    [Fact]
    public async Task AnalyzeAsync_Should_ReturnNotRepository_When_GitFails()
    {
        var runner = new StubCommandRunner(exitCode: 128);

        var actual = await new GitAnalyzer(runner).AnalyzeAsync("/repo", TestContext.Current.CancellationToken);

        actual.Should().Be(MTPR.Agent.Core.Models.Repositories.GitInfo.NotRepository);
    }

    [Fact]
    public async Task AnalyzeAsync_Should_ReturnNotRepository_When_GitIsMissing()
    {
        var actual = await new GitAnalyzer(new ThrowingCommandRunner()).
            AnalyzeAsync("/repo", TestContext.Current.CancellationToken);

        actual.IsRepository.Should().BeFalse();
    }
}
