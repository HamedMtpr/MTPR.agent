using System.Runtime.InteropServices;
using MTPR.Agent.Cli.CommandLine;
using MTPR.Agent.Client;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Cli.Tests;

public sealed class CommandLineTests : UnitTest, IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "mtpr-cli-line-" + Guid.NewGuid().ToString("N"));

    public CommandLineTests()
    {
        Directory.CreateDirectory(root);
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private string Endpoint => Path.Combine(root, "endpoint.json");

    public void Dispose() => TestDirectory.Delete(root);

    [Theory]
    [InlineData("--help")]
    [InlineData("help")]
    public async Task Help_Should_ShowTheCommands(string argument)
    {
        var (exitCode, output, error) = await runAsync([argument]);

        exitCode.Should().Be(CliCommandLine.Succeeded);
        output.Should().StartWith("Usage: MTPR.Agent.Cli <command> [options]").And.Contain("--approve <ask|yes|no>");
        error.Should().BeEmpty();
    }

    [Theory]
    [InlineData(new string[0], "Name a command.")]
    [InlineData(new[] { "fly" }, "The command 'fly' is not known.")]
    [InlineData(new[] { "status", "--workspace", "." }, "The command status has no option --workspace.")]
    [InlineData(new[] { "run", "--approve" }, "The option --approve needs a value.")]
    [InlineData(new[] { "run", "--kind", "feature", "--kind", "bugFix", "Add a feature." }, "The option --kind is given twice.")]
    [InlineData(new[] { "run" }, "The command run needs a task, such as run \"Add a test for the parser.\"")]
    [InlineData(new[] { "message" }, "The command message needs a text, such as message \"What does the parser do?\"")]
    [InlineData(new[] { "message", "--conversation", "last", "Go", "on." }, "The option --conversation takes current or new, not 'last'.")]
    [InlineData(new[] { "message", "--approve", "maybe", "Go", "on." }, "The option --approve takes ask, yes or no, not 'maybe'.")]
    [InlineData(new[] { "message", "--kind", "bugFix", "Go", "on." }, "The command message has no option --kind.")]
    [InlineData(new[] { "run", "--continue", "fix", "Fix", "it." }, "A continuation takes no task, *")]
    [InlineData(new[] { "run", "--continue", "fix", "--kind", "bugFix" }, "A continuation takes no task, *")]
    [InlineData(new[] { "run", "--continue", "fix", "--target", "Sample.csproj" }, "A continuation takes no task, *")]
    [InlineData(new[] { "run", "--continue", "fix", "--id", "fix" }, "A continuation takes no task, *")]
    [InlineData(new[] { "run", "--approve", "maybe", "Add a feature." }, "The option --approve takes ask, yes or no, not 'maybe'.")]
    [InlineData(new[] { "attach", "--approve", "always" }, "The option --approve takes ask, yes or no, not 'always'.")]
    [InlineData(new[] { "close" }, "The command close needs the session to close, such as close session-1.")]
    [InlineData(new[] { "close", "session-1", "session-2" }, "The command close needs the session to close, such as close session-1.")]
    [InlineData(new[] { "sessions", "all" }, "The command sessions takes no 'all'.")]
    public async Task Cli_Should_RefuseACommandThatItCannotUnderstand(string[] arguments, string message)
    {
        var (exitCode, output, error) = await runAsync(arguments);

        exitCode.Should().Be(CliCommandLine.Misused);
        output.Should().BeEmpty();
        error.ReplaceLineEndings("\n").Split('\n')[0].Should().Match(message);
        error.Should().Contain("Usage: MTPR.Agent.Cli <command> [options]");
    }

    [Fact]
    public async Task Cli_Should_SayThatNoServiceRuns_WhenThereIsNoEndpointFile()
    {
        var (exitCode, _, error) = await runAsync(["status"]);

        exitCode.Should().Be(CliCommandLine.Failed);
        error.Should().Be($"No agent service runs: the endpoint file '{Endpoint}' does not exist. Start the service with MTPR.Agent.Service.{Environment.NewLine}");
    }

    [Fact]
    public async Task Cli_Should_SayThatTheEndpointFileHoldsNoHandshake()
    {
        await File.WriteAllTextAsync(Endpoint, "not json", Token);

        var (exitCode, _, error) = await runAsync(["sessions"]);

        exitCode.Should().Be(CliCommandLine.Failed);
        error.Should().StartWith($"The endpoint file '{Endpoint}' holds no handshake of the agent service. ");
    }

    [Fact]
    public async Task Cli_Should_SayThatTheEndpointFileCannotBeRead()
    {
        // Another program holds the file.
        using (FileStream held = new(Endpoint, FileMode.Create, FileAccess.ReadWrite, FileShare.None))
        {
            var (exitCode, _, error) = await runAsync(["status"]);

            exitCode.Should().Be(CliCommandLine.Failed);
            error.Should().StartWith($"The endpoint file '{Endpoint}' of the agent service cannot be read. ");
        }

        // A directory is no file of a service.
        var (failed, _, reason) = await runAsync(["status", "--endpoint-file", root]);

        failed.Should().Be(CliCommandLine.Failed);
        reason.Should().StartWith($"The endpoint file '{root}' of the agent service cannot be read. ");
    }

    [Fact]
    public async Task Cli_Should_SayThatTheServiceCannotBeReached()
    {
        EndpointFile.Write(Endpoint, new(ServiceProtocol.Version, new("http://127.0.0.1:9/"), "the-secret"));

        var (exitCode, _, error) = await runAsync(["stop"]);

        exitCode.Should().Be(CliCommandLine.Failed);
        error.Should().Be("The agent service cannot be reached." + Environment.NewLine);
    }

    [Fact]
    public async Task Program_Should_ShowTheCommands()
    {
        (await Program.Main(["--help"])).Should().Be(CliCommandLine.Succeeded);
    }

    [Fact]
    public void StopSignal_Should_CancelItsToken_AndKeepTheProcessRunningUntilTheRunEnded()
    {
        using StopSignal stop = new();
        PosixSignalContext context = new(PosixSignal.SIGINT);

        stop.Handle(context);

        context.Cancel.Should().BeTrue();
        stop.Token.IsCancellationRequested.Should().BeTrue();
    }

    [Fact]
    public void Environment_Should_BeTheOneOfTheProcess()
    {
        var actual = CliEnvironment.OfProcess();

        actual.CurrentDirectory.Should().Be(Environment.CurrentDirectory);
        actual.EndpointFile.Should().Be(EndpointFile.DefaultPath);
    }

    private async Task<(int ExitCode, string Output, string Error)> runAsync(string[] arguments)
    {
        using StringWriter output = new();
        using StringWriter error = new();

        var exitCode = await CliCommandLine.RunAsync(arguments, TextReader.Null, output, error, new(root, Endpoint), Token);

        return (exitCode, output.ToString(), error.ToString());
    }
}
