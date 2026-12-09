using MTPR.Agent.Core.Models.Monitoring;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Models.Monitoring;

public sealed class RunReportTests : UnitTest
{
    [Fact]
    public void Describe_Should_NameTheCallsTheTokensTheCostAndTheDurations()
    {
        var report = create(cost: 0.01234m, [new("gpt-4o-mini", 3, 1_200, 340, false, 0.01234m)]);

        report.TotalTokens.Should().Be(1_540);
        report.TokensAreEstimated.Should().BeFalse();
        report.Describe().Should().Be(
            "3 model call(s), 1200 + 340 tokens, 0.0123 USD; 5 tool call(s), 2 command(s); 12.5 s in total, 7.2 s in the model, 4.0 s in tools.");
    }

    [Fact]
    public void Describe_Should_SayThatTokensWereEstimated_AndThatTheCostIsNotKnown()
    {
        var report = create(cost: null, [new("local-model", 3, 1_200, 340, true, null)]);

        report.TokensAreEstimated.Should().BeTrue();
        report.Describe().Should().StartWith("3 model call(s), 1200 + 340 tokens (estimated), unknown cost; ");
    }

    [Fact]
    public void ModelUsage_Should_AddItsTokens()
    {
        new ModelUsage("m", 1, 10, 5, false, null).TotalTokens.Should().Be(15);
    }

    private static RunReport create(decimal? cost, IReadOnlyList<ModelUsage> models) =>
        new(
            TimeSpan.FromSeconds(12.5),
            3,
            1,
            TimeSpan.FromSeconds(7.2),
            1_200,
            340,
            cost,
            "USD",
            5,
            TimeSpan.FromSeconds(4),
            2,
            TimeSpan.FromSeconds(3),
            models,
            [new ToolUsage("read_file", 5, 1, TimeSpan.FromSeconds(4), TimeSpan.FromSeconds(2))]);
}
