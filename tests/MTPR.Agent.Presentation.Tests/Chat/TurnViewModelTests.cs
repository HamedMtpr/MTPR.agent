using MTPR.Agent.Client;
using MTPR.Agent.Presentation.Chat;
using MTPR.Agent.Presentation.Formatting;
using MTPR.Agent.Presentation.Tests.TestDoubles;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Presentation.Tests.Chat;

public sealed class TurnViewModelTests : UnitTest
{
    private static readonly ToolCallInfo reading = Events.Call("read_file", """{"path":"README.md"}""");

    [Fact]
    public void Turn_Should_ShowTheMessageOfTheUser()
    {
        var turn = turnOf(Events.Started("run-1"));

        turn.Run.Should().Be("run-1");
        turn.Author.Should().Be("You");
        turn.Time.Should().Be(Wording.TimeOf(Events.Moment));
        turn.Divider.Should().BeEmpty();
        turn.Remark.Should().BeEmpty();
        turn.IsMessage.Should().BeTrue();
        turn.Text.Should().Be(Events.Question);
        turn.IsRightToLeft.Should().BeFalse();

        // Nothing came of it yet.
        turn.HasSteps.Should().BeFalse();
        turn.StepsTitle.Should().Be("0 steps");
        turn.DroppedSteps.Should().BeEmpty();
        turn.AreStepsShown.Should().BeTrue();
        turn.Steps.Should().BeEmpty();
        turn.Outcome.Should().BeNull();
        turn.Answer.Should().BeEmpty();
    }

    [Fact]
    public void Turn_Should_ShowTheMessageOfAnotherClient_InTheDirectionOfItsScript()
    {
        // Persian: "what does this sample in C# do?", in which the sign of the name of the language stays behind its letter.
        const string persian = "\u0627\u06CC\u0646 \u0646\u0645\u0648\u0646\u0647 C# \u0686\u0647 \u0645\u06CC\u200C\u06A9\u0646\u062F\u061F";

        TurnViewModel turn = new(Events.Started("run-2", text: persian, client: "console"), Events.OwnName, "A new conversation begins here.");

        turn.Author.Should().Be("console");
        turn.Text.Should().Be(persian.Replace("C#", "C#\u200E", StringComparison.Ordinal));
        turn.IsRightToLeft.Should().BeTrue();
        turn.Divider.Should().Be("A new conversation begins here.");
    }

    [Theory]
    [InlineData("coding", "general", "", Events.Question, "Coding task, which is no part of the conversation.")]
    [InlineData("engineering", "bugFix", "task-7", Events.Question, "Engineering task 'task-7' (Bug fix), which is no part of the conversation.")]
    [InlineData("continuation", "general", "task-7", "Continuation of the task 'task-7'.", "Engineering task, which is no part of the conversation.")]
    public void Turn_Should_SayThatAnotherTaskIsNoMessage(string kind, string engineeringKind, string identifier, string text, string remark)
    {
        var turn = turnOf(Events.Started("run-1", new TaskInfo(kind, kind == "continuation" ? "" : Events.Question, engineeringKind, "", identifier)));

        turn.Text.Should().Be(text);
        turn.Remark.Should().Be(remark);
        turn.IsMessage.Should().BeFalse();
    }

    [Fact]
    public void Turn_Should_CutAMessageThatNobodyReadsToItsEnd() =>
        turnOf(Events.Started("run-1", text: new string('x', 20_001))).Text.Should().Be(new string('x', 20_000) + "...");

    [Fact]
    public void Steps_Should_ShowTheCallsOfTools_AndWhatHappenedBetweenThem()
    {
        var turn = turnOf(Events.Started("run-1"));
        List<string?> raised = [];

        turn.PropertyChanged += (_, changed) => raised.Add(changed.PropertyName);

        // The turn says itself that the run started, and the calls of the model are counted beside the chat.
        turn.Report(Events.Reported("runStarted", Events.Question, 0)).Should().BeNull();
        turn.Report(Events.Reported("modelRequested", "2 messages")).Should().BeNull();
        turn.HasSteps.Should().BeFalse();

        turn.Report(Events.Reported("modelCommented", "I read the **README** first.")).Should().BeNull();
        turn.Report(Events.CallStarted(reading))!.Subject.Should().Be("README.md");
        turn.Report(Events.CallEnded(reading with { Status = "succeeded" }, seconds: 3)).Should().BeNull();
        turn.Report(Events.Reported("modelRetried", "The call failed with the status 503 and is tried again."));
        turn.Report(Events.Reported("conversationDigested", "The conversation goes on with a digest."));

        // An event that a later version of the protocol added can say less than the ones of today.
        turn.Report(new() { Sequence = 9, Type = ServiceEventTypes.Agent, Time = Events.Moment, Run = "run-1" });

        turn.HasSteps.Should().BeTrue();
        turn.StepsTitle.Should().Be("4 steps");
        turn.Steps.Should().HaveCount(4);
        turn.Steps[0].Should().BeOfType<CommentStep>().Which.Blocks.Should().ContainSingle().Which.Spans.Should().Contain(new FormattedSpan("README", FormattedStyles.Bold));
        turn.Steps[1].Should().BeOfType<ToolCallViewModel>().Which.Should().Match<ToolCallViewModel>(call => call.HasSucceeded && call.Duration == "3.0 s");
        turn.Steps[2].Should().BeEquivalentTo(
            new { Title = "Model retried", Text = "The call failed with the status 503 and is tried again.", IsProblem = true, Time = Wording.TimeOf(Events.Moment) });
        turn.Steps[3].Should().BeEquivalentTo(new { Title = "Conversation digested", IsProblem = false });
        raised.Should().Contain([nameof(TurnViewModel.HasSteps), nameof(TurnViewModel.StepsTitle)]);
    }

    [Fact]
    public void Steps_Should_ShowTheCallsThatACallMakes_BelowIt()
    {
        var turn = turnOf(Events.Started("run-1"));
        var verification = Events.Call("verify_change", """{"target":"Sample.slnx"}""");
        var build = Events.Call("build_project", """{"target":"Sample.slnx"}""", "call-1-1.1") with { Parent = "call-1-1" };

        turn.Report(Events.CallStarted(verification));
        turn.Report(Events.CallStarted(build))!.Title.Should().Be("Build project");
        turn.Report(Events.CallEnded(build with { Status = "succeeded" }));
        turn.Report(Events.CallEnded(verification with { Status = "succeeded" }));

        var shown = turn.Steps.Should().ContainSingle().Which.Should().BeOfType<ToolCallViewModel>().Which;

        shown.Title.Should().Be("Verify change");
        shown.Steps.Should().ContainSingle().Which.HasSucceeded.Should().BeTrue();

        // A step whose call is not known stands for itself, and an end whose start is not known shows the call all the same.
        turn.Report(Events.CallEnded(build with { Id = "call-1-1.2", Status = "failed", Result = "The build failed." }));

        turn.Steps.Should().HaveCount(2);
        turn.Steps[1].Should().BeOfType<ToolCallViewModel>().Which.Note.Should().Be("The build failed.");
    }

    [Fact]
    public void Steps_Should_SayOnceThatACallWasDenied()
    {
        var turn = turnOf(Events.Started("run-1"));

        turn.Report(Events.CallStarted(reading));
        turn.Report(Events.CallDenied(reading));
        turn.Report(Events.CallEnded(reading with { Status = "denied", Result = "The settings deny it." }));

        turn.Steps.Should().ContainSingle().Which.Should().BeOfType<ToolCallViewModel>().Which.Note.Should().Be("The settings deny it.");

        // A denial whose call is not shown has no other place.
        turn.Report(Events.CallDenied(reading));
        turn.Report(Events.Reported("permissionDenied", "read_file: The settings deny it."));

        turn.Steps.Skip(1).Should().AllBeOfType<NoticeStep>().And.HaveCount(2).And.OnlyContain(notice => ((NoticeStep)notice).IsProblem);
    }

    [Fact]
    public void Steps_Should_ShowTheWordsOfTheAgent_WhenAnEventDoesNotDescribeItsCall()
    {
        var turn = turnOf(Events.Started("run-1"));

        turn.Report(Events.Reported("toolStarted", "read_file (call-1-1)")).Should().BeNull();
        turn.Report(Events.Reported("toolCompleted", "read_file (call-1-1): Succeeded")).Should().BeNull();

        turn.Steps.Cast<NoticeStep>().Select(notice => (notice.Title, notice.Text, notice.IsProblem)).Should().Equal(
            ("Tool started", "read_file (call-1-1)", false), ("Tool completed", "read_file (call-1-1): Succeeded", false));
    }

    [Fact]
    public void Steps_Should_KeepOnlyTheNewestPlanOpen()
    {
        var turn = turnOf(Events.Started("run-1"));
        const string plan = """{"steps":[{"description":"Read the class","status":"in_progress"}]}""";

        var first = turn.Report(Events.CallStarted(Events.Call("update_plan", plan)))!;

        first.IsExpanded.Should().BeTrue();

        var second = turn.Report(Events.CallStarted(Events.Call("update_plan", plan, "call-2-1")))!;

        first.IsExpanded.Should().BeFalse();
        second.IsExpanded.Should().BeTrue();
    }

    [Fact]
    public void Steps_Should_GoWhenTheUserClosesThem_AndLeaveOutTheOldestOnesOfALongRun()
    {
        TurnViewModel turn = new(Events.Started("run-1"), Events.OwnName, string.Empty) { MaxSteps = 3 };

        for (var number = 1; number <= 5; number++)
        {
            turn.Report(Events.Reported("warning", $"Warning {number}"));
        }

        turn.Steps.Cast<NoticeStep>().Select(notice => notice.Text).Should().Equal("Warning 3", "Warning 4", "Warning 5");
        turn.StepsTitle.Should().Be("5 steps");
        turn.DroppedSteps.Should().Be("2 earlier steps left out.");

        turn.AreStepsShown = false;

        turn.Steps.Should().BeEmpty();
        turn.HasSteps.Should().BeTrue();
        turn.StepsTitle.Should().Be("5 steps");
    }

    [Fact]
    public void Decisions_Should_StandAtTheCallThatTheyAreAbout()
    {
        var turn = turnOf(Events.Started("run-1"));

        var first = turn.Report(Events.CallStarted(reading))!;
        var second = turn.Report(Events.CallStarted(reading with { Id = "call-1-2" }))!;

        turn.Report(Events.CallStarted(Events.Call("run_command", "{}", "call-1-3")));
        turn.Ask(Events.Requested("run-1-approval-1").Approval!);
        turn.Decide(Events.Answered("run-1-approval-1", approved: true), "Approved by you");

        first.Approval.Should().BeEmpty();
        second.Approval.Should().Be("Approved by you");
        turn.Steps.Should().HaveCount(3);
    }

    [Fact]
    public void Decisions_Should_BeStepsOfTheirOwn_WhenNoCallIsKnownThatTheyAreAbout()
    {
        var turn = turnOf(Events.Started("run-1"));

        turn.Ask(Events.Requested("run-1-approval-1", "write_file").Approval!);
        turn.Ask(Events.Requested("run-1-approval-2", "run_command").Approval!);
        turn.Decide(Events.Answered("run-1-approval-1", approved: false), "Denied by you");
        turn.Decide(Events.Expired("run-1-approval-2"), "Not answered in time");

        // Nobody asked for this one, or its decision is shown already.
        turn.Decide(Events.Answered("run-1-approval-1", approved: true), "Approved by console");

        turn.Steps.Cast<NoticeStep>().Select(notice => (notice.Title, notice.Text, notice.IsProblem)).Should().Equal(
            ("Denied by you", "Write file", false), ("Not answered in time", "Run command", true));
    }

    [Fact]
    public void End_Should_ShowTheAnswer_AndThatNothingWorksAnyMore()
    {
        var turn = turnOf(Events.Started("run-1"));
        var call = turn.Report(Events.CallStarted(reading))!;

        turn.Ask(Events.Requested("run-1-approval-1").Approval!);
        turn.End(RunOutcome.Of(new("succeeded", "# Answer\n\nThe sample greets people.", 2, null)));

        turn.Outcome!.Succeeded.Should().BeTrue();
        turn.Answer.Select(block => block.Kind).Should().Equal(FormattedBlockKind.Heading, FormattedBlockKind.Paragraph);
        call.State.Should().Be(ToolCallState.Stopped);

        // A decision that comes too late belongs to nothing.
        turn.Decide(Events.Answered("run-1-approval-1", approved: true), "Approved by you");

        call.Approval.Should().BeEmpty();
        turn.Steps.Should().ContainSingle();
    }

    private static TurnViewModel turnOf(ServiceEvent started) => new(started, Events.OwnName, string.Empty);
}
