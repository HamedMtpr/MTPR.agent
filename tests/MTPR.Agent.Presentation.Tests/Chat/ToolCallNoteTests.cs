using MTPR.Agent.Client;
using MTPR.Agent.Presentation.Chat;
using MTPR.Agent.Presentation.Tests.TestDoubles;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Presentation.Tests.Chat;

public sealed class ToolCallNoteTests : UnitTest
{
    private static readonly ChangeInfo oneFile = new("src/Greeter.cs", "modified", 3, 1, "");
    private static readonly ChangeInfo otherFile = new("src/Greeting.cs", "added", 1200, 0, "");

    [Theory]
    [InlineData(6, 0, 0, "6 tests passed")]
    [InlineData(1, 0, 2, "1 test passed, 2 skipped")]
    [InlineData(6, 1, 0, "1 of 6 tests failed")]
    [InlineData(1, 1, 1, "1 of 1 test failed, 1 skipped")]
    [InlineData(0, 0, 0, "No test ran")]
    [InlineData(0, 0, 3, "No test ran, 3 skipped")]
    public void Of_Should_SayWhatTheTestsDid(int executed, int failed, int skipped, string expected)
    {
        var call = Events.Call("run_tests") with { Tests = new(executed, failed, skipped, []) };

        ToolCallNote.Of(call, failed == 0 ? ToolCallState.Succeeded : ToolCallState.Failed).Should().Be(expected);
    }

    [Theory]
    [InlineData(1, 0, "1 error")]
    [InlineData(0, 2, "2 warnings")]
    [InlineData(2, 1, "2 errors, 1 warning")]
    public void Of_Should_CountTheMessagesOfTheCompiler(int errors, int warnings, string expected)
    {
        var call = Events.Call("build_project") with
        {
            Result = "Exit code: 1",
            Diagnostics =
            [
                .. Enumerable.Repeat(new DiagnosticInfo("src/Greeter.cs", 1, 1, "error", "CS0103", "The name does not exist."), errors),
                .. Enumerable.Repeat(new DiagnosticInfo("src/Greeter.cs", 1, 1, "warning", "CS0168", "The variable is never used."), warnings),
            ],
        };

        ToolCallNote.Of(call, ToolCallState.Failed).Should().Be(expected);
    }

    [Fact]
    public void Of_Should_SayHowMuchChanged()
    {
        var call = Events.Call("edit_file");

        ToolCallNote.Of(call with { Changes = [oneFile] }, ToolCallState.Succeeded).Should().Be("+3 -1");
        ToolCallNote.Of(call with { Changes = [oneFile, otherFile] }, ToolCallState.Succeeded).Should().Be("2 files, +1,203 -1");
        ToolCallNote.Of(call with { Changes = [oneFile], FurtherChanges = 4 }, ToolCallState.Succeeded).Should().Be("5 files, more than +3 -1");
        ToolCallNote.Of(call with { Changes = [oneFile], Tests = new(2, 1, 0, []) }, ToolCallState.Failed).Should().Be("1 of 2 tests failed, +3 -1");
    }

    [Fact]
    public void Of_Should_SayHowFarThePlanIs()
    {
        const string plan = """
            {"steps":[{"description":"Read","status":"done"},{"description":"Write","status":"in_progress"},{"description":"Test","status":"pending"}]}
            """;

        ToolCallNote.Of(Events.Call("update_plan", plan), ToolCallState.Succeeded).Should().Be("1 of 3 steps done");
    }

    [Fact]
    public void Of_Should_SayWhyAPlanWithoutStepsWasRefused()
    {
        var call = Events.Call("update_plan", """{"steps":"Read, then write."}""") with { Result = "The argument 'steps' must be an array." };

        ToolCallNote.Of(call, ToolCallState.Failed).Should().Be("The argument 'steps' must be an array.");
        ToolCallNote.Of(call, ToolCallState.Succeeded).Should().BeEmpty();
    }

    [Fact]
    public void Of_Should_SayWhatWentWrong_AndNothingAboutACallThatDidItsWork()
    {
        var call = Events.Call("read_file") with { Result = "\nThe file 'NOTES.md' does not exist.\nThe folder has README.md." };

        ToolCallNote.Of(call, ToolCallState.Failed).Should().Be("The file 'NOTES.md' does not exist.");
        ToolCallNote.Of(call, ToolCallState.Denied).Should().Be("The file 'NOTES.md' does not exist.");
        ToolCallNote.Of(call with { Result = null }, ToolCallState.Failed).Should().BeEmpty();
        ToolCallNote.Of(call, ToolCallState.Succeeded).Should().BeEmpty();
    }
}
