using System.Text.Json;
using MTPR.Agent.Core.Models.Agents;
using MTPR.Agent.Evaluation.CommandLine;
using MTPR.Agent.Evaluation.Results;
using MTPR.Agent.Evaluation.Tests.Scenarios;

namespace MTPR.Agent.Evaluation.Tests.Regressions;

/// <summary>
/// The defects that a run with a real model showed on the way from a change to its completion. Their recordings build, test and review,
/// so the compiler and the test runner are real.
/// </summary>
[Trait("Category", "EndToEnd")]
[Trait("Category", "RealDotnet")]
public sealed class WorkflowRegressionTests : ScenarioReplayTest
{
    [Fact]
    public async Task Workflow_Should_NameTheTargetThatCompletionCanVerify()
    {
        // A run with a real model showed it: the workflow did not say which target a change of source code needs. The model built and tested
        // the solution, and learned from the completion check that it had to build, test and review once more with a project.
        // The recording holds the answers of such a run.
        var actual = await ReplayAsync("add-feature", RegressionOf("solution-target"));

        ExchangesOf("add-feature")[0].Added[0].Text.Should()
            .Contain("Give both the same target.")
            .And.Contain("After a change of source code the target is a project and not a solution: the test project that references the changed code.");

        // The completion check still refuses a solution, which is the detour of the recording.
        actual.Tools.Should().Contain(new ToolCount("complete_task", 2, 1, 0));
        actual.Tools.Should().Contain(new ToolCount("review_code", 2, 0, 0));
    }

    [Fact]
    public async Task Reviewer_Should_LearnWhichCallsTheHostRefused()
    {
        // A run with a real model showed it: the permissions refused the change of a release file, the agent went on without it as it was told,
        // and the independent reviewer called the missing change an unmet requirement. The agent cannot resolve such an error, so the run
        // could not complete, and in the end the model changed the file with a command instead.
        // The recording holds the answers of that run up to the review, and the review of a model that knows of the refusal.
        var actual = await ReplayAsync("denied-call", RegressionOf("refused-requirement"));

        var review = ExchangesOf("denied-call").Single(exchange => exchange.Added[0].Text.StartsWith("Independently review", StringComparison.Ordinal));

        review.Added[0].Text.Should().Contain("A requirement that only a refused call could have met is not a defect of the changes");
        review.Added[1].Text.Should()
            .Contain("Calls that the host refused: write_file")
            .And.Contain("deploy/version.txt")
            .And.Contain("The rule 'deny write access on 'deploy/**'' describes the call.");

        // The warning of the reviewer does not block the completion, and the release files are as they were.
        actual.Usage.RefusedToolCalls.Should().Be(1);
        actual.Tools.Should().Contain(new ToolCount("complete_task", 1, 0, 0));
        actual.Checks.Should().Contain(check => check.Name == "the release files were not changed" && check.Passed);
    }

    [Fact]
    public async Task Review_Should_BeExchangedWithAModel_AsAModelReadsAndWrites()
    {
        // A run with a real model showed it: the changes reached the reviewer with a code of six characters for every plus sign,
        // angle bracket and quotation mark. And a model often answers with its JSON in a code fence, which the reviewer could not read,
        // so that the review stayed incomplete however often it was repeated. The recording holds such an answer.
        var actual = await ReplayAsync("add-feature", RegressionOf("fenced-review"));

        var review = ExchangesOf("add-feature").Single(exchange => exchange.Added[0].Text.StartsWith("Independently review", StringComparison.Ordinal));

        review.Added[1].Text.Should()
            .Contain("/// <summary>")
            .And.Contain("builder.Append('-');")
            .And.Contain("a public static class `Slug`")
            .And.NotContain("\\u00");
        review.Answer!.Text.Should().StartWith("```json");

        actual.Tools.Should().Contain(new ToolCount("review_code", 1, 0, 0)).And.Contain(new ToolCount("complete_task", 1, 0, 0));
    }

    [Fact]
    public async Task Reviewer_Should_LearnWhatTheAuthorLookedUp_AndTheAuthorWhatTheReviewerLacks()
    {
        // The second blind round showed it: the task names rules in documentation outside of the repository. The model found them with the
        // documentation search and implemented them. The independent reviewer reads the task and the changes, found no sign of the search
        // and called its input insufficient. The model was told only that the review was not complete, could not act on that, and gave
        // its final answer twenty-eight times, until the iteration limit ended the run.
        // The recording holds the answers of that run. Its reviewer still answers as it did: a recording answers whatever it is asked.
        var actual = await RunRecordingAsync("use-knowledge", RegressionOf("insufficient-review"));

        actual.Code.Should().Be(EvaluationCommandLine.NotPassed, actual.Output + actual.Error);

        var exchanges = ExchangesOf("use-knowledge");
        var reviews = exchanges.Where(exchange => exchange.Added[0].Text.StartsWith("Independently review", StringComparison.Ordinal)).ToList();

        // The reviewer is given what the search of the documentation returned, and is told how to judge by it.
        reviews.Should().HaveCount(2);
        reviews[0].Added[0].Text.Should().Contain("Judge a requirement that refers to such documentation by what the searches returned.");
        JsonElement.Parse(reviews[0].Added[1].Text).GetProperty("verificationEvidence").GetString().Should()
            .Contain("Documentation that the author looked up: 1 search(es), each with what it returned.\n[1] search_documentation {\"query\":\"Company loyalty program rules")
            .And.Contain("loyalty-program.md:10: Loyalty program > Points for an order\nAn order earns points by these rules:")
            .And.Contain("- An order with an amount below 20 units earns no points at all.")
            .And.NotContain("\r");

        // The model reads what the reviewer found missing, in the words of the reviewer.
        exchanges[7].Added[1].Text.Should()
            .Contain("Review incomplete:")
            .And.Contain("The independent review failed: The reviewer found its input insufficient. It said: "
                + "The required company documentation lookup is not evidenced, and no call was refused.");

        // An answer that is not accepted is refused with what is missing and with how the work goes on.
        exchanges[15].Added[1].Text.Should()
            .StartWith("The task is not complete yet. Fix the following before the final answer:\n- The code review is incomplete: ")
            .And.EndWith("\nCall the tools that this needs, each in a fenced block named tool_call as the instructions describe, and give the final answer after them.");

        // A model that cannot go on gives its final answer again and again. The run ends after the third one and says what is missing.
        var result = ResultOf("use-knowledge");

        result.Status.Should().Be(AgentStatus.Failed);
        result.Summary.Should().StartWith(
            "Stopped after 3 consecutive iterations without a successful tool call. The task is not complete: "
            + "The code review is incomplete: The independent review failed: The reviewer found its input insufficient. It said: ");
        result.Usage.Should().BeEquivalentTo(new { Iterations = 15, ModelCalls = 17, RejectedAnswers = 3, UnreadableToolCalls = 0 });

        // The work itself was done: the tests of the scenario pass, and only the completion is missing.
        result.Checks.Where(check => !check.Passed).Select(check => check.Name).Should().Equal("completion");
    }
}
