using MTPR.Agent.Client;
using MTPR.Agent.Presentation.Chat;
using MTPR.Agent.Presentation.Tests.TestDoubles;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Presentation.Tests.Chat;

public sealed class ToolCallViewModelTests : UnitTest
{
    private static readonly ToolCallInfo reading = Events.Call("read_file", """{"path":"README.md"}""");

    [Fact]
    public void Call_Should_SayWhatTheAgentDoes_WhileTheToolWorks()
    {
        ToolCallViewModel call = new(reading, Events.Moment);

        call.Title.Should().Be("Read file");
        call.Subject.Should().Be("README.md");
        call.Time.Should().Be(Wording.TimeOf(Events.Moment));
        call.State.Should().Be(ToolCallState.Running);
        (call.IsRunning, call.HasSucceeded, call.HasFailed).Should().Be((true, false, false));
        call.Note.Should().BeEmpty();
        call.Duration.Should().BeEmpty();
        call.Approval.Should().BeEmpty();
        call.Steps.Should().BeEmpty();
        call.IsExpanded.Should().BeFalse();
        call.Details.Should().BeNull();
    }

    [Fact]
    public void Call_Should_SayHowItEnded_AndShowItsDetailsWhenTheUserOpensIt()
    {
        ToolCallViewModel call = new(reading, Events.Moment);
        List<string?> raised = [];

        call.PropertyChanged += (_, changed) => raised.Add(changed.PropertyName);
        call.End(reading with { Status = "succeeded", Result = "# Sample" }, Events.Moment.AddSeconds(2.44));

        call.State.Should().Be(ToolCallState.Succeeded);
        (call.IsRunning, call.HasSucceeded, call.HasFailed).Should().Be((false, true, false));
        call.Duration.Should().Be("2.4 s");
        call.Note.Should().BeEmpty();
        call.IsExpanded.Should().BeFalse();
        raised.Should().Contain(
        [
            nameof(ToolCallViewModel.State), nameof(ToolCallViewModel.IsRunning), nameof(ToolCallViewModel.HasSucceeded),
            nameof(ToolCallViewModel.HasFailed), nameof(ToolCallViewModel.Duration),
        ]);

        call.IsExpanded = true;

        call.Details!.Output.Should().Be("# Sample");
        call.Details.Should().BeSameAs(call.Details);

        call.IsExpanded = false;

        call.Details.Should().BeNull();
    }

    [Theory]
    [InlineData("""{"path":"src/Shop/Cart.cs"}""", "src/Shop/Cart.cs", true)]
    [InlineData("""{"path":"src\\Shop\\Cart.cs"}""", "src\\Shop\\Cart.cs", true)]
    [InlineData("""{"path":"README.md"}""", "README.md", false)]
    [InlineData("""{"command":"dotnet test tests/Shop.Tests"}""", "dotnet test tests/Shop.Tests", false)]
    public void Call_Should_SayWhetherItIsAboutAPath_WhoseEndSaysMoreThanItsBeginning(string arguments, string subject, bool expected)
    {
        ToolCallViewModel call = new(Events.Call("read_file", arguments), Events.Moment);

        call.Subject.Should().Be(subject);
        call.IsAboutPath.Should().Be(expected);
    }

    [Theory]
    [InlineData("denied", ToolCallState.Denied)]
    [InlineData("failed", ToolCallState.Failed)]
    [InlineData("timedOut", ToolCallState.Failed)]
    public void Call_Should_SayWhyItDidNotDoItsWork(string status, ToolCallState expected)
    {
        ToolCallViewModel call = new(reading, Events.Moment);

        call.End(reading with { Status = status, Result = "The tool did not read the file." }, Events.Moment.AddMilliseconds(999));

        call.State.Should().Be(expected);
        (call.IsRunning, call.HasSucceeded, call.HasFailed).Should().Be((false, false, true));
        call.Note.Should().Be("The tool did not read the file.");
        call.Duration.Should().BeEmpty();
        call.IsExpanded.Should().BeFalse();
    }

    [Fact]
    public void Call_Should_OpenItself_WhenItSaysSomethingThatTheUserShouldSee()
    {
        DiagnosticInfo warning = new("a.cs", 1, 1, "warning", "CS0168", "The variable is never used.");

        openedBy(reading with { Changes = [new("a.cs", "added", 1, 0, "")] }).Should().BeTrue();
        openedBy(reading with { Tests = new(2, 1, 0, []) }).Should().BeTrue();
        openedBy(reading with { Tests = new(2, 0, 0, []) }).Should().BeFalse();
        openedBy(reading with { Diagnostics = [warning] }).Should().BeFalse();
        openedBy(reading with { Diagnostics = [warning, warning with { Severity = "error" }] }).Should().BeTrue();

        static bool openedBy(ToolCallInfo ended)
        {
            ToolCallViewModel call = new(reading, Events.Moment);

            call.End(ended with { Status = "succeeded" }, Events.Moment);

            return call.IsExpanded;
        }
    }

    [Fact]
    public void Call_Should_StayOpen_AndShowItsResult_WhenTheUserOpenedItWhileItRan()
    {
        ToolCallViewModel call = new(reading, Events.Moment) { IsExpanded = true };
        var details = call.Details!;
        List<string?> raised = [];

        details.Arguments.Should().Contain("README.md");
        details.Output.Should().BeEmpty();

        call.PropertyChanged += (_, changed) => raised.Add(changed.PropertyName);
        call.End(reading with { Status = "succeeded", Result = "# Sample" }, Events.Moment);

        call.IsExpanded.Should().BeTrue();
        call.Details!.Output.Should().Be("# Sample");
        raised.Should().Contain(nameof(ToolCallViewModel.Details));
    }

    [Fact]
    public void Plan_Should_BeOpenFromTheBeginning()
    {
        ToolCallViewModel call = new(Events.Call("update_plan", """{"steps":[{"description":"Read","status":"pending"}]}"""), Events.Moment);

        call.IsPlan.Should().BeTrue();
        call.Details!.Plan.Should().ContainSingle();
    }

    [Fact]
    public void Call_Should_SayThatItWasStopped_AndHowItsRequestWasDecided()
    {
        ToolCallViewModel call = new(reading, Events.Moment) { Approval = "Approved by you" };

        call.Stop();

        call.Approval.Should().Be("Approved by you");
        call.State.Should().Be(ToolCallState.Stopped);
        (call.IsRunning, call.HasSucceeded, call.HasFailed).Should().Be((false, false, false));
    }
}
