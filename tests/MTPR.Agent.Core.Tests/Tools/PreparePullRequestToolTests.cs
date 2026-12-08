using System.Text.Json;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Models.Coding;
using MTPR.Agent.Core.Tests.TestDoubles;
using MTPR.Agent.Core.Tools;

namespace MTPR.Agent.Core.Tests.Tools;

public sealed class PreparePullRequestToolTests : WorkspaceTestBase
{
    private const string baseCommit = "0123456789abcdef0123456789abcdef01234567";
    private const string arguments = """{ "title": "fix(orders): apply the discount once", "summary": "The discount is applied once." }""";

    private readonly CodingSession session = new();

    [Fact]
    public async Task ExecuteAsync_Should_PrepareThePullRequest_FromTheEvidenceOfTheTaskAndFromGit()
    {
        verify();
        var commands = new ScriptedCommandRunner(answer);

        var actual = await execute(arguments, commands);

        actual.Status.Should().Be(ToolStatus.Succeeded);
        session.PullRequest.Should().NotBeNull();
        session.PullRequest!.Title.Should().Be("fix(orders): apply the discount once");
        session.PullRequest.Body.ReplaceLineEndings("\n").Should().Be(
            """
            ## Summary

            The discount is applied once.

            ## Task

            Orders with a discount get the wrong total.

            ## Changes

            Branch `fix/discount`, 2 commit(s) since the start of the task. 3 files changed, 14 insertions(+), 3 deletions(-).

            - `docs/Old.md` (deleted)
            - `src/Shop/Copy.cs` (copied)
            - `src/Shop/OrderCalculator.cs` (modified)
            - `src/Shop/Renamed.cs` (renamed)
            - `src/Shop/Types.cs` (modified)
            - `src/Shop/سفارش.cs` (added)
            - `tests/Shop.Tests/OrderTests.cs` (added)

            ### Commits

            - 2222222 fix(orders): apply the discount once
            - 1111111 test(orders): reproduce the wrong total

            ## Verification

            - Build: passed
            - Tests: passed, 13 executed
            - Code review: not performed for the current changes

            > **Not committed:** 2 file(s) have changes that are not committed. Commit them before the pull request is opened.
            """.ReplaceLineEndings("\n"));
        actual.Content.Should().Be(
            "The pull request is prepared and kept with the task. A later change or test run discards it."
            + $"{Environment.NewLine}{Environment.NewLine}# fix(orders): apply the discount once{Environment.NewLine}{Environment.NewLine}{session.PullRequest.Body}");
        commands.Commands.Should().Equal(
            "git -c core.quotePath=false -c core.safecrlf=false rev-parse --abbrev-ref HEAD",
            $"git -c core.quotePath=false -c core.safecrlf=false log --no-decorate --oneline -n 50 {baseCommit}..HEAD",
            $"git -c core.quotePath=false -c core.safecrlf=false diff --name-status {baseCommit}",
            "git -c core.quotePath=false -c core.safecrlf=false ls-files --others --exclude-standard",
            $"git -c core.quotePath=false -c core.safecrlf=false diff --shortstat {baseCommit}",
            "git -c core.quotePath=false -c core.safecrlf=false status --porcelain");
    }

    [Fact]
    public async Task ExecuteAsync_Should_PutTheTitleOnOneLine()
    {
        verify();

        await execute("""{ "title": "  fix(orders):\n apply the discount once ", "summary": " Once. " }""", new ScriptedCommandRunner(answer));

        session.PullRequest!.Title.Should().Be("fix(orders): apply the discount once");
        session.PullRequest.Body.Should().StartWith($"## Summary{Environment.NewLine}{Environment.NewLine}Once.{Environment.NewLine}");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public async Task ExecuteAsync_Should_Fail_When_AGitCommandFails(int failing)
    {
        verify();
        var count = 0;
        var commands = new ScriptedCommandRunner(command => count++ == failing ? new CommandResult(128, "fatal: not a git repository") : answer(command));

        var actual = await execute(arguments, commands);

        actual.Status.Should().Be(ToolStatus.Failed);
        actual.Content.Should().Be("Git could not describe the changes of the task. Look at the repository with git status.");
        commands.Commands.Should().HaveCount(failing + 1);
        session.PullRequest.Should().BeNull();
    }

    [Theory]
    [InlineData("", "The title needs one line of at most 120 characters.")]
    [InlineData("  \n ", "The title needs one line of at most 120 characters.")]
    [InlineData("0123456789012345678901234567890123456789012345678901234567890123456789012345678901234567890123456789012345678901234567890", "The title needs one line of at most 120 characters.")]
    public async Task ExecuteAsync_Should_Fail_When_TheTitleIsBlankOrTooLong(string title, string expected)
    {
        verify();
        var commands = new ScriptedCommandRunner(answer);

        var actual = await execute(JsonSerializer.Serialize(new { title, summary = "Summary." }), commands);

        actual.Status.Should().Be(ToolStatus.Failed);
        actual.Content.Should().Be(expected);
        commands.Commands.Should().BeEmpty();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(6_001)]
    public async Task ExecuteAsync_Should_Fail_When_TheSummaryIsBlankOrTooLong(int length)
    {
        verify();

        var actual = await execute(JsonSerializer.Serialize(new { title = "Title", summary = new string('x', length) }), new ScriptedCommandRunner(answer));

        actual.Status.Should().Be(ToolStatus.Failed);
        actual.Content.Should().Be("The summary needs text of at most 6000 characters.");
    }

    [Fact]
    public async Task ExecuteAsync_Should_Fail_When_TheTaskChangedNothing()
    {
        session.RecordBuild(true);
        session.RecordTests(true, 13);

        var actual = await execute(arguments, new ScriptedCommandRunner(answer));

        actual.Status.Should().Be(ToolStatus.Failed);
        actual.Content.Should().Be("The task has not changed anything, so there is nothing to describe in a pull request.");
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public async Task ExecuteAsync_Should_Fail_When_TheChangesAreNotVerified(bool built, bool tested)
    {
        session.SetReviewBaseCommit(baseCommit);
        session.RecordChange("src/Shop/OrderCalculator.cs");
        session.RecordBuild(built);
        session.RecordTests(tested, 13);
        var commands = new ScriptedCommandRunner(answer);

        var actual = await execute(arguments, commands);

        actual.Status.Should().Be(ToolStatus.Failed);
        actual.Content.Should().Be("Build the code and run every test first. A pull request is prepared for changes that are verified.");
        commands.Commands.Should().BeEmpty();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public async Task ExecuteAsync_Should_Fail_When_TheCommitFromBeforeTheFirstChangeIsNotKnown(string? commit)
    {
        if (commit is not null)
        {
            session.SetReviewBaseCommit(commit);
        }

        session.RecordChange("src/Shop/OrderCalculator.cs");
        session.RecordBuild(true);
        session.RecordTests(true, 13);

        var actual = await execute(arguments, new ScriptedCommandRunner(answer));

        actual.Status.Should().Be(ToolStatus.Failed);
        actual.Content.Should().StartWith("The commit from before the first change is not known");
    }

    [Fact]
    public void Definition_Should_RequireTheTitleAndTheSummary()
    {
        var definition = new PreparePullRequestTool(session, new ScriptedCommandRunner(answer), Root).Definition;

        definition.Name.Should().Be("prepare_pull_request");
        definition.ParametersSchema.GetProperty("required").EnumerateArray().Select(name => name.GetString()).Should().Equal("title", "summary");
    }

    private void verify()
    {
        session.SetTaskRequirements("Orders with a discount get the wrong total.");
        session.SetReviewBaseCommit(baseCommit);
        session.RecordChange("src/Shop/OrderCalculator.cs");
        session.RecordBuild(true);
        session.RecordTests(true, 13);
    }

    private Task<ToolResult> execute(string json, ScriptedCommandRunner commands) =>
        new PreparePullRequestTool(session, commands, Root).ExecuteAsync(CreateCall("prepare_pull_request", json), TestContext.Current.CancellationToken);

    private static CommandResult answer(IReadOnlyList<string> command) =>
        new(
            0,
            command[4] switch
            {
                "rev-parse" => "fix/discount\n",
                "log" => "2222222 fix(orders): apply the discount once\r\n1111111 test(orders): reproduce the wrong total\r\n",
                "diff" when command[5] == "--name-status" =>
                    "M\tsrc/Shop/OrderCalculator.cs\nR087\tsrc/Shop/Old.cs\tsrc/Shop/Renamed.cs\nC100\tsrc/Shop/Old.cs\tsrc/Shop/Copy.cs\n"
                    + "D\tdocs/Old.md\nT\tsrc/Shop/Types.cs\nA\tsrc/Shop/سفارش.cs\nnot a change\n\twithout a status\n",
                "ls-files" => "tests/Shop.Tests/OrderTests.cs\n\n",
                "diff" => " 3 files changed, 14 insertions(+), 3 deletions(-)\n",
                _ => " M src/Shop/OrderCalculator.cs\n?? tests/Shop.Tests/OrderTests.cs\n"
            });
}
