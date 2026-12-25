using MTPR.Agent.Client;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Presentation.Tests;

public sealed class RunOutcomeTests : UnitTest
{
    [Fact]
    public void Outcome_Should_SayHowTheRunEnded_WhatItUsed_AndWhatItCost()
    {
        UsageInfo usage = new(12.34, 10.1, 2.04, 1.5, ModelCalls: 4, ModelRetries: 1, PromptTokens: 12345, CompletionTokens: 678, TokensEstimated: false, Cost: 0.01234m, "USD", ToolCalls: 5, Commands: 1);

        var actual = RunOutcome.Of(new("succeeded", "The greeting is changed.", 3, usage));

        actual.Title.Should().Be("Succeeded after 3 iterations");
        actual.Succeeded.Should().BeTrue();
        actual.Summary.Should().Be("The greeting is changed.");
        actual.Cost.Should().Be("0.0123 USD");
        actual.Usage.Should().Equal(
            "4 model calls, 1 retried",
            "12,345 prompt tokens and 678 completion tokens",
            "5 tool calls, 1 command",
            "12.3 s in all: model 10.1 s, tools 2.0 s, commands 1.5 s");
    }

    [Fact]
    public void Outcome_Should_SayThatTheTokensAreEstimated_AndThatTheCostIsNotKnown()
    {
        UsageInfo usage = new(1, 1, 0, 0, ModelCalls: 1, ModelRetries: 0, PromptTokens: 1, CompletionTokens: 1, TokensEstimated: true, Cost: null, "USD", ToolCalls: 0, Commands: 0);

        var actual = RunOutcome.Of(new("resourceLimitReached", "The run used up its model calls.", 1, usage));

        actual.Title.Should().Be("Resource limit reached after 1 iteration");
        actual.Succeeded.Should().BeFalse();
        actual.Cost.Should().Be("Unknown: the settings give no price for the model");
        actual.Usage[0].Should().Be("1 model call, 0 retried");
        actual.Usage[1].Should().Be("1 prompt token and 1 completion token (estimated)");
    }

    [Fact]
    public void Outcome_Should_SayThatTheAgentReportedNoUsage()
    {
        var actual = RunOutcome.Of(new("cancelled", "The run was stopped.", 0, Usage: null));

        actual.Title.Should().Be("Cancelled after 0 iterations");
        actual.Cost.Should().Be("Unknown");
        actual.Usage.Should().Equal("The agent reported no usage.");
    }

    [Fact]
    public void Outcome_Should_SayNothingAboutFiles_When_TheServiceDoesNot()
    {
        var actual = RunOutcome.Of(new("succeeded", "Done.", 1, Usage: null));

        actual.Changes.Should().BeEmpty();
        actual.ChangedFiles.Should().BeEmpty();
    }

    [Fact]
    public void Outcome_Should_SayThatTheAnswerToAMessageChangedNoFile()
    {
        var actual = RunOutcome.Of(new("succeeded", "It greets people.", 1, Usage: null) { ChangedFiles = [] });

        actual.Changes.Should().Be("No file changed");
        actual.ChangedFiles.Should().BeEmpty();
    }

    [Fact]
    public void Outcome_Should_NameTheFilesThatTheAnswerToAMessageChanged()
    {
        var actual = RunOutcome.Of(new("succeeded", "Done.", 1, Usage: null) { ChangedFiles = ["src/Greeter.cs", ""] });

        actual.Changes.Should().Be("2 files changed");
        actual.ChangedFiles.Should().Equal("src/Greeter.cs", "a file whose path is not known");
    }

    [Theory]
    [InlineData(50, 50, "src/File50.cs")]
    [InlineData(51, 51, "and 1 more changed file")]
    [InlineData(62, 51, "and 12 more changed files")]
    public void Outcome_Should_CutALongListOfFiles(int files, int lines, string last)
    {
        List<string> changed = [.. Enumerable.Range(1, files).Select(number => $"src/File{number}.cs")];

        var actual = RunOutcome.Of(new("succeeded", "Done.", 1, Usage: null) { ChangedFiles = changed });

        actual.Changes.Should().Be($"{files} files changed");
        actual.ChangedFiles.Should().HaveCount(lines);
        actual.ChangedFiles[^1].Should().Be(last);
    }

    [Fact]
    public void Outcome_Should_NeedTheEndOfARun()
    {
        var act = () => RunOutcome.Of(null!);

        act.Should().Throw<ArgumentNullException>();
    }
}
