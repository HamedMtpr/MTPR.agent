using MTPR.Agent.Client;
using MTPR.Agent.Presentation.Chat;
using MTPR.Agent.Presentation.Tests.TestDoubles;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Presentation.Tests.Chat;

public sealed class ToolCallDetailsTests : UnitTest
{
    [Fact]
    public void Details_Should_ShowTheTextThatTheModelGot_WhenNothingSaysTheSameInABetterForm()
    {
        ToolCallDetails details = new(Events.Call("read_file", """{"path":"README.md"}""") with { Result = "# Sample" });

        details.Output.Should().Be("# Sample");
        details.IsOutputOpen.Should().BeTrue();
        details.Difference.Should().BeEmpty();
        details.Plan.Should().BeEmpty();
        details.Changes.Should().BeEmpty();
        details.FurtherChanges.Should().BeEmpty();
        details.Diagnostics.Should().BeEmpty();
        details.Failures.Should().BeEmpty();
    }

    [Fact]
    public void Details_Should_ShowTheArgumentsAsAPersonReadsThem()
    {
        ToolCallDetails details = new(Events.Call("write_file", "{\"path\":\"a.md\",\"content\":\"\u0633\u0644\u0627\u0645\"}"));

        details.Arguments.ReplaceLineEndings("\n").Should().Be("{\n  \"path\": \"a.md\",\n  \"content\": \"\u0633\u0644\u0627\u0645\"\n}");

        // The call has not ended yet.
        details.Output.Should().BeEmpty();
    }

    [Fact]
    public void Details_Should_ShowTheStepsOfAPlan()
    {
        ToolCallDetails details = new(Events.Call("update_plan", """{"steps":[{"description":"Read","status":"done"}]}""") with { Result = "The plan is saved." });

        details.Plan.Should().Equal(new PlanStep("Read", true, false));
        details.Output.Should().Be("The plan is saved.");
        details.IsOutputOpen.Should().BeFalse();
    }

    [Fact]
    public void Details_Should_ShowTheChangesOfFiles()
    {
        ChangeInfo change = new("src/Greeter.cs", "modified", 1, 1, "@@ -1 +1 @@\n-Hello\n+Good day\n");
        var call = Events.Call("edit_file") with { Result = "The file is changed.", Changes = [change] };

        ToolCallDetails one = new(call);
        ToolCallDetails many = new(call with { Changes = [.. Enumerable.Repeat(change, 6)], FurtherChanges = 3 });

        one.Changes.Should().ContainSingle().Which.IsExpanded.Should().BeTrue();
        one.FurtherChanges.Should().BeEmpty();
        one.IsOutputOpen.Should().BeFalse();
        many.Changes.Should().HaveCount(6).And.OnlyContain(shown => !shown.IsExpanded);
        many.FurtherChanges.Should().Be("And 3 more changed files.");
    }

    [Fact]
    public void Details_Should_ShowTheMessagesOfTheCompiler()
    {
        ToolCallDetails details = new(Events.Call("build_project") with
        {
            Result = "Exit code: 1",
            Diagnostics =
            [
                new("src/Greeter.cs", 12, 9, "error", "CS0103", "The name 'greeting' does not exist."),
                new("src/Sample.csproj", 0, 0, "warning", "NU1701", "The package was restored for another framework."),
            ],
        });

        details.Diagnostics.Should().Equal(
            new DiagnosticLine("src/Greeter.cs(12,9)", "CS0103", "The name 'greeting' does not exist.", IsError: true),
            new("src/Sample.csproj", "NU1701", "The package was restored for another framework.", IsError: false));
        details.IsOutputOpen.Should().BeFalse();
    }

    [Fact]
    public void Details_Should_ShowTheTestsThatFailed_AndTheTextOfTestsThatPassed()
    {
        var call = Events.Call("run_tests") with { Result = "Exit code: 1" };
        FailedTestInfo failure = new("Sample.Tests.Greets", "Expected Hello, but found Good day.");

        ToolCallDetails failed = new(call with { Tests = new(2, 1, 0, [failure]) });
        ToolCallDetails passed = new(call with { Tests = new(2, 0, 0, []) });

        failed.Failures.Should().Equal(failure);
        failed.IsOutputOpen.Should().BeFalse();
        passed.Failures.Should().BeEmpty();
        passed.IsOutputOpen.Should().BeTrue();
    }

    [Fact]
    public void Details_Should_ShowADifferenceThatTheCallReadAsOne()
    {
        const string difference = "Exit code: 0\ndiff --git a/a.txt b/a.txt\n--- a/a.txt\n+++ b/a.txt\n@@ -1 +1 @@\n-before\n+after\n";

        ToolCallDetails details = new(Events.Call("git", """{"operation":"diff"}""") with { Result = difference });

        details.Difference.Where(line => line.IsAdded || line.IsDeleted).Select(line => line.Text).Should().Equal("before", "after");
        details.Output.Should().BeEmpty();
        details.IsOutputOpen.Should().BeTrue();
    }
}
