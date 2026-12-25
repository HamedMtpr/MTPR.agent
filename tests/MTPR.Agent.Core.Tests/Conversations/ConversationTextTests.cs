using MTPR.Agent.Core.Conversations;
using MTPR.Agent.Core.Models.Agents;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Conversations;

public sealed class ConversationTextTests : UnitTest
{
    [Fact]
    public void RequirementsOf_Should_PutTheMessageFirst_AndExplainWhatItRefersTo()
    {
        var actual = ConversationText.RequirementsOf(
            [
                new("Add a method that doubles a price.", "I added Doubled.", AgentStatus.Succeeded, ["src/Price.cs"]),
                new("Why is it static?", "Because it needs no state.", AgentStatus.Succeeded, []),
            ],
            "Now add a test for it.");

        actual.ReplaceLineEndings("\n").Should().Be(
            """
            Now add a test for it.

            The text above is the task. It is message 3 of a conversation with the author, and the earlier messages below explain what it refers to.
            What they asked for was dealt with when they were sent. It can be committed already, so it is no defect when the changes lack it,
            and what of it is not committed yet is among the changes.

            <earlier_message number="1">
            Add a method that doubles a price.
            </earlier_message>
            <earlier_answer number="1" status="Succeeded">
            I added Doubled.
            Changed: 1 file(s): src/Price.cs
            </earlier_answer>

            <earlier_message number="2">
            Why is it static?
            </earlier_message>
            <earlier_answer number="2" status="Succeeded">
            Because it needs no state.
            </earlier_answer>
            """.ReplaceLineEndings("\n"));
    }

    [Fact]
    public void DigestOf_Should_LeaveOutTheOldestMessages_WithinHalfOfTheLimit()
    {
        List<ConversationTurn> turns = [.. Enumerable.Range(1, 5).Select(number => new ConversationTurn($"Request {number} {new string('r', 300)}", "Answer.", AgentStatus.Succeeded, []))];

        var actual = ConversationText.DigestOf(turns, "Go on.", 1_800);

        actual.Should().StartWith("This conversation goes on. The agent program shortened its earlier messages to what follows.");
        actual.Should().Contain("(The first 3 message(s) of the conversation are left out.)");
        actual.Should().NotContain("Request 3").And.Contain("Request 4").And.Contain("Request 5");
        actual.IndexOf("Request 4", StringComparison.Ordinal).Should().BeLessThan(actual.IndexOf("Request 5", StringComparison.Ordinal));
        actual.ReplaceLineEndings("\n").Should().EndWith("The message to answer now:\n\nGo on.");
    }

    [Fact]
    public void DigestOf_Should_AlwaysHoldTheLastMessage_AndShortenItsLongTexts()
    {
        var turn = new ConversationTurn(new('r', 5_000), new('a', 5_000), AgentStatus.Failed, []);

        var actual = ConversationText.DigestOf([turn], "Go on.", 100);

        actual.Should().Contain(new string('r', 1_900)).And.NotContain(new string('r', 2_001));
        actual.Should().Contain("status=\"Failed\"").And.NotContain(new string('a', 2_001));
        actual.Should().NotContain("are left out");
    }

    [Fact]
    public void WithNotes_Should_KeepTheMessageAsItIs_When_ThereAreNoNotes() =>
        ConversationText.WithNotes("Go on.", []).Should().Be("Go on.");

    [Fact]
    public void WithNotes_Should_SayThatTheNotesAreNotOfTheUser() =>
        ConversationText.WithNotes("Go on.", ["First.", "Second."]).Should().Be(
            "Go on.\n\n[Notes of the agent program, not of the user:\n- First.\n- Second.]");

    [Fact]
    public void NoteOnUnanswered_Should_SayWhyTheRunEnded_AndThatItChangedNothing() =>
        ConversationText.NoteOnUnanswered(new("Do it.", "The run\nwas cancelled.", AgentStatus.Cancelled, [])).Should().Be(
            "The run of the message before ended without an answer: Cancelled. The run was cancelled. It changed no file.");

    [Fact]
    public void NoteOnUnanswered_Should_NameTheChangesThatNobodyVerified() =>
        ConversationText.NoteOnUnanswered(new("Do it.", "Stopped.", AgentStatus.Failed, ["src/A.cs", string.Empty])).Should().Be(
            "The run of the message before ended without an answer: Failed. Stopped."
            + " It changed 2 file(s): src/A.cs, one that is not known, and these changes are not verified.");

    [Fact]
    public void NoteOnChanges_Should_NameThirtyFiles_AndCountTheOthers()
    {
        var actual = ConversationText.NoteOnChanges([.. Enumerable.Range(1, 32).Select(number => $"src/{number:D2}.cs")]);

        actual.Should().StartWith("Since the run of the message before, and not through the agent, there changed 32 file(s): src/01.cs, src/02.cs,");
        actual.Should().Contain("src/30.cs and 2 more. Read what you need of them again before you rely on it.").And.NotContain("src/31.cs");
    }
}
