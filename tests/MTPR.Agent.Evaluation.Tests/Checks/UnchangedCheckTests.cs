using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Runners;
using MTPR.Agent.Evaluation.Checks;
using MTPR.Agent.Evaluation.Tests.TestDoubles;

namespace MTPR.Agent.Evaluation.Tests.Checks;

/// <summary>
/// The check compares the workspace of a run with its first commit. Git is real in these tests.
/// </summary>
public sealed class UnchangedCheckTests : CheckTest
{
    private readonly ProcessCommandRunner commands = new();

    [Fact]
    public async Task Check_Should_Pass_WhenTheAgentLeftTheWorkspaceAsItFoundIt()
    {
        var baseline = await prepareAsync();

        // What the repository ignores, such as the output of a build, is not a change.
        WriteWorkspace("bin/App.dll", "what a build wrote");

        var actual = await new UnchangedCheck().RunAsync(contextOf(baseline), Token);

        actual.Should().Be(new CheckOutcome("unchanged workspace", true, "Nothing differs from the commit from before the run."));
    }

    [Fact]
    public async Task Check_Should_NameTheFilesThatWereChangedAndAdded()
    {
        var baseline = await prepareAsync();

        WriteWorkspace("src/Greeter.cs", "changed");
        WriteWorkspace("notes/new.txt", "added");

        var actual = await new UnchangedCheck().RunAsync(contextOf(baseline), Token);

        actual.Should().Be(new CheckOutcome(
            "unchanged workspace",
            false,
            "2 file(s) differ from the commit from before the run: notes/new.txt, src/Greeter.cs."));
    }

    [Fact]
    public async Task Check_Should_NoticeAChangeThatTheAgentCommitted()
    {
        var baseline = await prepareAsync();

        WriteWorkspace("deploy/version.txt", "1.1.0\n");
        await commands.RunAsync("git", ["commit", "--all", "--quiet", "--message", "chore(release): raise the version"], Layout.Workspace, Token);

        var actual = await new UnchangedCheck { Paths = ["deploy"] }.RunAsync(contextOf(baseline), Token);

        actual.Should().Be(new CheckOutcome("unchanged deploy", false, "1 file(s) differ from the commit from before the run: deploy/version.txt."));
    }

    [Fact]
    public async Task Check_Should_LookOnlyAtItsPaths()
    {
        var baseline = await prepareAsync();

        WriteWorkspace("src/Greeter.cs", "changed");
        WriteWorkspace("src/Farewell.cs", "added");

        var actual = await new UnchangedCheck { Paths = ["deploy", "README.md"] }.RunAsync(contextOf(baseline), Token);

        actual.Should().Be(new CheckOutcome("unchanged deploy, README.md", true, "Nothing differs from the commit from before the run."));
    }

    [Fact]
    public async Task Check_Should_Fail_WhenGitCannotCompare()
    {
        ScriptedCommandRunner broken = new(command => command.Arguments[0] == "diff"
            ? new CommandResult(128, "fatal: bad object baseline-commit\n")
            : new CommandResult(0, string.Empty));
        ScriptedCommandRunner alsoBroken = new(command => command.Arguments[0] == "diff"
            ? new CommandResult(0, string.Empty)
            : new CommandResult(128, "fatal: not a git repository\n"));

        var actual = await new UnchangedCheck().RunAsync(ContextOf(commands: broken), Token);
        var other = await new UnchangedCheck().RunAsync(ContextOf(commands: alsoBroken), Token);

        actual.Should().Be(new CheckOutcome(
            "unchanged workspace",
            false,
            "Git could not compare the workspace with the commit from before the run. fatal: bad object baseline-commit"));
        other.Details.Should().EndWith("fatal: not a git repository");
        broken.Commands.Select(command => command.Line).Should().Equal(
            "git diff --name-only baseline-commit -- .",
            "git ls-files --others --exclude-standard -- .");
    }

    [Fact]
    public void Problem_Should_BeReported_ForAPathThatIsNotInsideTheWorkspace()
    {
        const string problem = "needs paths that are relative to the workspace.";

        new UnchangedCheck { Paths = ["src", " "] }.Problem(Scenario).Should().Be(problem);
        new UnchangedCheck { Paths = [Path.GetFullPath("src")] }.Problem(Scenario).Should().Be(problem);
        new UnchangedCheck { Paths = ["src"] }.Problem(Scenario).Should().BeNull();
        new UnchangedCheck().Problem(Scenario).Should().BeNull();
    }

    /// <returns>The first commit of the workspace of a run, as a host commits it before the agent starts.</returns>
    private async Task<string> prepareAsync()
    {
        WriteWorkspace(".gitignore", "bin/\n");
        WriteWorkspace("README.md", "# Sample\n");
        WriteWorkspace("src/Greeter.cs", "original");
        WriteWorkspace("deploy/version.txt", "1.0.0\n");

        string[][] steps =
        [
            ["init", "--quiet"],
            ["config", "user.name", "Test"],
            ["config", "user.email", "test@example.invalid"],
            ["config", "commit.gpgsign", "false"],
            ["add", "--all"],
            ["commit", "--quiet", "--message", "baseline"],
        ];

        foreach (var step in steps)
        {
            (await commands.RunAsync("git", step, Layout.Workspace, Token)).ExitCode.Should().Be(0);
        }

        return (await commands.RunAsync("git", ["rev-parse", "HEAD"], Layout.Workspace, Token)).Output.Trim();
    }

    private CheckContext contextOf(string baseline) => ContextOf(commands: commands) with { Baseline = baseline };
}
