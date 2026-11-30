using Mtpr.TestUtilities;
using MTPR.Agent.Core.Options;

namespace MTPR.Agent.Core.Tests.Repositories;

public sealed class RepositoryAnalysisOptionsTests : UnitTest
{
    [Fact]
    public void Constructor_Should_UseDefault_When_NoValueIsGiven() =>
        new RepositoryAnalysisOptions().MaxSourceFiles.Should().Be(RepositoryAnalysisOptions.DefaultMaxSourceFiles);

    [Fact]
    public void Constructor_Should_Throw_When_ValueIsNegative()
    {
        var act = () => new RepositoryAnalysisOptions(-1);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }
}
