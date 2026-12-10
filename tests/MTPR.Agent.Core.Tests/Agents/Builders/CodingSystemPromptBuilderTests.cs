using MTPR.Agent.Core.Abstractions.Agents;
using MTPR.Agent.Core.Builders;
using MTPR.Agent.Core.Models;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Agents.Builders;

public sealed class CodingSystemPromptBuilderTests : UnitTest
{
    [Fact]
    public void Build_Should_AppendWorkflow_To_InnerPrompt()
    {
        var inner = Substitute.For<ISystemPromptBuilder>();
        inner.Build(Arg.Any<IReadOnlyList<ToolDefinition>>()).Returns("BASE");

        var actual = new CodingSystemPromptBuilder(inner).Build([]);

        actual.Should().StartWith("BASE");
        actual.Should().Contain("Coding workflow").And.Contain("complete_task");
    }

    [Fact]
    public void Build_Should_PlaceReviewBetweenTestsAndCompletion()
    {
        var inner = Substitute.For<ISystemPromptBuilder>();
        inner.Build(Arg.Any<IReadOnlyList<ToolDefinition>>()).Returns("BASE");

        var actual = new CodingSystemPromptBuilder(inner).Build([]);

        var tests = actual.IndexOf("run_tests", StringComparison.Ordinal);
        var review = actual.IndexOf("review_code", StringComparison.Ordinal);
        var completion = actual.IndexOf("complete_task", StringComparison.Ordinal);
        tests.Should().BePositive();
        review.Should().BeGreaterThan(tests);
        completion.Should().BeGreaterThan(review);
        actual.Should().Contain("A later change or test run discards the review");
    }

    [Fact]
    public void Build_Should_DescribeARunThatEndsWithAnAnswer_When_ThePermissionsAreReadOnly()
    {
        var inner = Substitute.For<ISystemPromptBuilder>();
        inner.Build(Arg.Any<IReadOnlyList<ToolDefinition>>()).Returns("BASE");

        var actual = new CodingSystemPromptBuilder(inner, readOnly: true).Build([]);

        actual.Should().StartWith("BASE");
        actual.Should().Contain("Read-only workflow. The permissions of this run are read-only");
        actual.Should().Contain("2. Give the final answer from what you found.");
        actual.Should().Contain("Do not repeat a refused call.");

        // The steps of the coding workflow would send the model into calls that the permissions refuse.
        actual.Should().NotContain("Coding workflow").And.NotContain("4. Build with build_project");
    }
}
