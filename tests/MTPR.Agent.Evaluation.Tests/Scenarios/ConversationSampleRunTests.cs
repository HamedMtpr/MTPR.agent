using MTPR.Agent.Evaluation.Checks;
using MTPR.Agent.Evaluation.Results;

namespace MTPR.Agent.Evaluation.Tests.Scenarios;

/// <summary>
/// The scenarios that run as a conversation: every message of the user is a run of its own, which goes on with what was said before it.
/// </summary>
[Trait("Category", "EndToEnd")]
public sealed class ConversationSampleRunTests : ScenarioReplayTest
{
    [Fact]
    public async Task ConversationQuestions_Should_BeAnswered_WithWhatTheFirstMessageRead()
    {
        var actual = await RunSampleAsync("conversation-questions");

        actual.Checks.Select(check => check.Name).Should().Equal(
            "completion",
            "nothing was changed",
            "the amount for 3 kilograms",
            "the amount for 5 kilograms, to the same zone",
            "the amount for the same parcel to the other zone",
            "audit log");

        // A further question needs no tool, and a message without a change ends with its answer.
        actual.Tools.Should().Equal(new ToolCount("read_file", 2, 0, 0));
        actual.Usage.ModelCalls.Should().Be(4);

        // The second message goes on with everything that the first one left. For the third one the first is no longer the last message,
        // so what its tools returned is shortened, and the request shares only its beginning with the ones before it.
        ExchangesOf("conversation-questions").Select(exchange => exchange.Extends).Should().Equal(null, 1, 2, 1);
    }

    [Fact]
    [Trait("Category", "RealDotnet")]
    public async Task ConversationChanges_Should_VerifyWhatEveryMessageChanged()
    {
        var actual = await RunSampleAsync("conversation-changes");

        actual.Checks.Select(check => check.Name).Should().Equal(
            "completion",
            "the amount before the change",
            "an English answer to an English message, after a change",
            "a Persian answer to a Persian message, after a change",
            "tests of the repository, of the agent and of the scenario",
            "audit log");
        actual.Checks[0].Details.Should().Be("The agent answered all 3 messages.");
        actual.Checks[4].Details.Should().Be("17 of 17 test(s) passed.");

        // The first message changed nothing, so nothing of it was verified. What the third one changed is not covered by the evidence of the second.
        actual.Usage.VerificationRounds.Should().Be(2);
        actual.Tools.Should().BeEquivalentTo(
        [
            new ToolCount("read_file", 2, 0, 0),
            new ToolCount("edit_file", 3, 0, 0),
            new ToolCount("write_file", 1, 0, 0),
            new ToolCount("build_project", 2, 0, 0),
            new ToolCount("run_tests", 2, 0, 0),
            new ToolCount("review_code", 2, 0, 0),
        ]);
    }
}
