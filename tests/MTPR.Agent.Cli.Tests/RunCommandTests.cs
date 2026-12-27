using MTPR.Agent.Cli.CommandLine;
using MTPR.Agent.Cli.Tests.TestDoubles;
using MTPR.Agent.Client;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Cli.Tests;

public sealed class RunCommandTests : CliTest
{
    [Theory]
    [InlineData("yes", "", "approved")]
    [InlineData("no", "", "denied")]
    [InlineData("ask", "y\n", "approved")]
    [InlineData("ask", "yes\n", "approved")]
    [InlineData("ask", "n\n", "denied")]
    [InlineData("ask", "", "denied")]
    public async Task Run_Should_ShowTheRunLive_AndAnswerItsRequestForApproval(string approve, string input, string decision)
    {
        await AskBeforeReadingAsync();
        Models.Enqueue(new ScriptedModel(ReadReadme, Answer));

        var actual = await CliAsync(["run", "--approve", approve, "Read", "the", "README."], input);

        actual.ExitCode.Should().Be(CliCommandLine.Succeeded, actual.Error);
        actual.Output.Should().Contain($"Session session-1 opened on '{Workspace}'.")
            .And.Contain("Run run-1 started by console: coding task: Read the README.")
            .And.Contain("Approval run-1-approval-1 requested: read_file: ")
            .And.Contain($"Approval run-1-approval-1 {decision} by console.")
            .And.Contain("Run run-1 ended: succeeded after ")
            .And.Contain(Answer)
            .And.Contain("Usage: 2 model call(s), 20 + 10 tokens, unknown cost; 1 tool call(s), 0 command(s);");
        actual.Error.Should().BeEmpty();
    }

    [Fact]
    public async Task Run_Should_StopTheRun_WhenTheUserPressesCtrlC()
    {
        Models.Enqueue(new ScriptedModel(ScriptedModel.Forever));

        using WatchedWriter output = new();
        using CancellationTokenSource stop = new();

        var running = CliAsync(
            ["run", "--kind", "bugFix", "--id", "explain", "--target", "Sample.csproj", "--checkpoints", "../checkpoints", "Explain the sample."],
            output: output,
            stop: stop);

        await output.WaitForAsync("taskStarted");
        await stop.CancelAsync();

        var actual = await running;

        actual.ExitCode.Should().Be(CliCommandLine.NotSucceeded);
        actual.Output.Should().Contain("Run run-1 started by console: engineering task 'explain' (bugFix): Explain the sample.")
            .And.Contain("Stopping run-1.")
            .And.Contain("Run run-1 ended: cancelled");
        (await Other.GetSessionAsync("session-1", Token)).Runs.Should().ContainSingle();
    }

    [Fact]
    public async Task Run_Should_ContinueATask()
    {
        Models.Enqueue(new ScriptedModel());

        var actual = await CliAsync(["run", "--continue", "missing", "--checkpoints", Path.Combine(Root, "checkpoints")]);

        actual.ExitCode.Should().Be(CliCommandLine.NotSucceeded);
        actual.Output.Should().Contain("continuation of the task 'missing'").And.Contain("Run run-1 ended: failed");
    }

    [Fact]
    public async Task Run_Should_OpenTheSessionWithTheKnowledgeOfTheWorkspace()
    {
        var documentation = Directory.CreateDirectory(Path.Combine(Root, "docs")).FullName;

        await File.WriteAllTextAsync(Path.Combine(documentation, "guide.md"), "# Guide\nGreet people politely.\n", Token);
        Models.Enqueue(new ScriptedModel(Answer));

        var actual = await CliAsync(["run", "--documentation", "../docs", "--documentation", documentation, "--memory", "../memory.json", "What does the sample do?"]);

        actual.ExitCode.Should().Be(CliCommandLine.Succeeded, actual.Error);
        actual.Output.Should().Contain("memoryStored");
        File.Exists(Path.Combine(Root, "memory.json")).Should().BeTrue();
    }

    [Fact]
    public async Task Run_Should_OpenTheSessionWithAMemoryAlone()
    {
        Models.Enqueue(new ScriptedModel(Answer));

        var actual = await CliAsync(["run", "--memory", "../memory.json", "What does the sample do?"]);

        actual.ExitCode.Should().Be(CliCommandLine.Succeeded, actual.Error);
        File.Exists(Path.Combine(Root, "memory.json")).Should().BeTrue();
    }

    [Fact]
    public async Task Run_Should_UseTheSessionThatIsOpenOnTheWorkspace()
    {
        await Other.OpenSessionAsync(new(Workspace), Token);
        Models.Enqueue(new ScriptedModel(Answer));

        var actual = await CliAsync(["run", "--workspace", Workspace + Path.DirectorySeparatorChar, "What does the sample do?"]);

        actual.ExitCode.Should().Be(CliCommandLine.Succeeded, actual.Error);
        actual.Output.Should().StartWith($"Session session-1 on '{Workspace}'.");
        (await Other.GetSessionsAsync(Token)).Should().ContainSingle();
    }

    [Fact]
    public async Task Run_Should_UseTheSessionThatIsOpenOnTheWorkspace_WhenALinkLeadsToIt()
    {
        await DirectoryLink.CreateAsync(Path.Combine(Root, "link"), Workspace, Token);
        await Other.OpenSessionAsync(new(Workspace), Token);
        Models.Enqueue(new ScriptedModel(Answer));

        var actual = await CliAsync(["run", "--workspace", "../link", "What does the sample do?"]);

        actual.ExitCode.Should().Be(CliCommandLine.Succeeded, actual.Error);
        actual.Output.Should().StartWith($"Session session-1 on '{Workspace}'.");
        (await Other.GetSessionsAsync(Token)).Should().ContainSingle();
    }

    [Fact]
    public async Task Run_Should_OpenASessionOfItsOwn_WhenThePathOfTheOpenOneDiffersOnlyInItsCase()
    {
        var (upper, lower) = await TestDirectory.CreateTwinsAsync(Path.Combine(Root, "twins"), Token);

        await Other.OpenSessionAsync(new(upper), Token);
        Models.Enqueue(new ScriptedModel(Answer));

        var actual = await CliAsync(["run", "--workspace", lower, "What does the sample do?"]);

        actual.ExitCode.Should().Be(CliCommandLine.Succeeded, actual.Error);
        actual.Output.Should().StartWith($"Session session-2 opened on '{lower}'.");
        (await Other.GetSessionAsync("session-1", Token)).Runs.Should().BeEmpty();
    }

    [Fact]
    public async Task Run_Should_FailWhenTheServiceRefusesTheTask()
    {
        Models.Enqueue(new ScriptedModel(Answer));

        var actual = await CliAsync(["run", "--kind", "general", "Explain the sample."]);

        actual.ExitCode.Should().Be(CliCommandLine.Failed);
        actual.Error.Should().Be("The session 'session-1' keeps no checkpoints, so it cannot run an engineering task." + Environment.NewLine);
    }

    [Fact]
    public async Task Run_Should_FindTheServiceThroughTheEndpointFileThatItIsGiven()
    {
        var other = await StartAsync(OptionsOf("other") with { EndpointFile = Path.Combine(Root, "other.json") });
        var client = ClientOf(other);

        Models.Enqueue(new ScriptedModel(Answer));

        var actual = await CliAsync(["run", "--endpoint-file", "../other.json", "What does the sample do?"]);

        actual.ExitCode.Should().Be(CliCommandLine.Succeeded, actual.Error);
        (await client.GetSessionsAsync(Token)).Should().ContainSingle();
        (await Other.GetSessionsAsync(Token)).Should().BeEmpty();
    }
}
