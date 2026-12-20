using MTPR.Agent.Core.Abstractions.Agents;
using MTPR.Agent.Core.Builders;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Options;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Agents.Builders;

public sealed class CodingSystemPromptBuilderTests : UnitTest
{
    [Fact]
    public void Build_Should_AppendWorkflow_To_InnerPrompt()
    {
        var inner = Substitute.For<ISystemPromptBuilder>();
        inner.Build(Arg.Any<IReadOnlyList<ToolDefinition>>(), ToolCallForm.Text).Returns("BASE");

        var actual = new CodingSystemPromptBuilder(inner).Build([], ToolCallForm.Text);

        actual.Should().StartWith("BASE");
        actual.Should().Contain("Coding workflow").And.Contain("complete_task");
    }

    [Fact]
    public void Build_Should_PlaceReviewBetweenTestsAndCompletion()
    {
        var inner = Substitute.For<ISystemPromptBuilder>();
        inner.Build(Arg.Any<IReadOnlyList<ToolDefinition>>(), ToolCallForm.Text).Returns("BASE");

        var actual = new CodingSystemPromptBuilder(inner).Build([], ToolCallForm.Text);

        var tests = actual.IndexOf("run_tests", StringComparison.Ordinal);
        var review = actual.IndexOf("review_code", StringComparison.Ordinal);
        var completion = actual.IndexOf("complete_task", StringComparison.Ordinal);
        tests.Should().BePositive();
        review.Should().BeGreaterThan(tests);
        completion.Should().BeGreaterThan(review);
        actual.Should().Contain("A later change or test run discards the review");
    }

    [Fact]
    public void Build_Should_NameTheTargetThatCompletionCanVerify()
    {
        var inner = Substitute.For<ISystemPromptBuilder>();
        inner.Build(Arg.Any<IReadOnlyList<ToolDefinition>>(), ToolCallForm.Text).Returns("BASE");

        var actual = new CodingSystemPromptBuilder(inner).Build([], ToolCallForm.Text);

        // Completion verifies changed source files against a project. A model that learns this at the end builds, tests and reviews twice.
        actual.Should().Contain("4. Build with build_project, then run the tests with run_tests. Give both the same target.");
        actual.Should().Contain("After a change of source code the target is a project and not a solution: the test project that references the changed code.");
    }

    [Fact]
    public void Build_Should_DescribeARunThatEndsWithAnAnswer_When_ThePermissionsAreReadOnly()
    {
        var inner = Substitute.For<ISystemPromptBuilder>();
        inner.Build(Arg.Any<IReadOnlyList<ToolDefinition>>(), ToolCallForm.Text).Returns("BASE");

        var actual = new CodingSystemPromptBuilder(inner, readOnly: true).Build([], ToolCallForm.Text);

        actual.Should().StartWith("BASE");
        actual.Should().Contain("Read-only workflow. The permissions of this run are read-only");
        actual.Should().Contain("2. Give the final answer from what you found.");
        actual.Should().Contain("Do not repeat a refused call.");

        // The steps of the coding workflow would send the model into calls that the permissions refuse.
        actual.Should().NotContain("Coding workflow").And.NotContain("4. Build with build_project");
    }

    [Fact]
    public void Build_Should_PassTheFormOfTheToolCalls_ToTheInnerPrompt()
    {
        var inner = Substitute.For<ISystemPromptBuilder>();
        inner.Build(Arg.Any<IReadOnlyList<ToolDefinition>>(), ToolCallForm.Native).Returns("NATIVE");

        var actual = new CodingSystemPromptBuilder(inner).Build([], ToolCallForm.Native);

        actual.Should().StartWith("NATIVE").And.Contain("Coding workflow");
    }

    [Fact]
    public void Build_Should_VerifyAChangeInOneCall_When_TheAgentIsOfferedVerifyChange()
    {
        var inner = Substitute.For<ISystemPromptBuilder>();
        inner.Build(Arg.Any<IReadOnlyList<ToolDefinition>>(), ToolCallForm.Text).Returns("BASE");

        var actual = new CodingSystemPromptBuilder(inner, verifyChange: true).Build([], ToolCallForm.Text);

        actual.Should().StartWith("BASE").And.Contain("Coding workflow. Follow it for every coding task:");
        actual.Should().Contain("4. Verify the change with verify_change.");
        actual.Should().Contain("build_project and run_tests remain for reproducing a bug and for the tests before the first change.");
        actual.Should().Contain("An error of the review or a reason for an incomplete review fails the verification.");
        actual.IndexOf("verify_change", StringComparison.Ordinal).Should().BeLessThan(actual.IndexOf("6. Call complete_task.", StringComparison.Ordinal));
        actual.Should().NotContain("4. Build with build_project");
    }

    [Fact]
    public void Build_Should_KeepTheReadOnlyWorkflow_When_TheAgentOnlyReads_WhateverTheSwitchOfVerifyChange()
    {
        var inner = Substitute.For<ISystemPromptBuilder>();
        inner.Build(Arg.Any<IReadOnlyList<ToolDefinition>>(), ToolCallForm.Text).Returns("BASE");

        var actual = new CodingSystemPromptBuilder(inner, readOnly: true, verifyChange: true).Build([], ToolCallForm.Text);

        actual.Should().Contain("Read-only workflow.").And.NotContain("verify_change");
    }
}
