using MTPR.Agent.Core.Exceptions;
using MTPR.Agent.Core.Models;
using MTPR.Agent.ProviderSimulator.CommandLine;
using MTPR.Agent.ProviderSimulator.Models;
using MTPR.Agent.ProviderSimulator.Recordings;

namespace MTPR.Agent.ProviderSimulator.Tests.CommandLine;

/// <summary>
/// The commands of the simulator: one serves, and the others talk to the one that serves.
/// </summary>
public sealed class SimulatorCommandLineTests : SimulatorTest
{
    private static readonly LanguageModelRequest request = RequestOf("gpt-4o", (ChatRole.System, "You are an agent."), (ChatRole.User, "List the files."));

    private string database => PathOf("simulator.db");

    [Theory]
    [InlineData("help")]
    [InlineData("--help")]
    public async Task Help_Should_ExplainTheCommands(string command)
    {
        var (code, output, error) = await runAsync([command]);

        code.Should().Be(SimulatorCommandLine.Succeeded);
        output.Should().Be(SimulatorCommandLine.Usage.ReplaceLineEndings("\n") + "\n");
        output.Should().Contain("serve [--port <port>]").And.Contain("answer <request>").And.Contain("export <run>");
        error.Should().BeEmpty();
    }

    [Theory]
    [InlineData("", "A command is missing.")]
    [InlineData("dance", "The command 'dance' is not known.")]
    [InlineData("waiting --loudly", "The option '--loudly' is not known for this command.")]
    [InlineData("serve --port", "The option '--port' needs a value.")]
    [InlineData("serve --port http", "The value 'http' of the option '--port' is not a whole number.")]
    [InlineData("show", "The command needs the number of a request.")]
    [InlineData("show twelve", "'twelve' is not the number of a request.")]
    [InlineData("answer 1 --address nowhere", "'nowhere' is not an address.")]
    [InlineData("answer", "The command needs the number of a request.")]
    [InlineData("answer 1 --fail sometimes", "'sometimes' is not a value of the option '--fail'.")]
    [InlineData("answer 1 --text x --finish never", "'never' is not a value of the option '--finish'.")]
    [InlineData("export", "The command needs the name of a run.")]
    [InlineData("import", "The command needs the file of a recording.")]
    public async Task Command_Should_SayWhatIsWrongWithACommandLine(string line, string expected)
    {
        var (code, output, error) = await runAsync(line.Split(' ', StringSplitOptions.RemoveEmptyEntries));

        code.Should().Be(SimulatorCommandLine.Misused);
        output.Should().BeEmpty();
        error.Should().Be($"{expected}\nThe command 'help' explains the commands.\n");
    }

    [Fact]
    public async Task Command_Should_SayThatNoSimulatorServesTheDatabase()
    {
        var named = await runAsync(["waiting", "--database", PathOf("other.db")]);
        var defaulted = await runAsync(["runs"]);

        named.Code.Should().Be(SimulatorCommandLine.Failed);
        named.Error.Should().Be(
            $"No simulator serves the database '{PathOf("other.db")}'. Start one with the command 'serve', or name its address with the option --address.\n");
        defaulted.Code.Should().Be(SimulatorCommandLine.Failed);
        defaulted.Error.Should().StartWith($"No simulator serves the database '{PathOf("default.db")}'.");
    }

    [Fact]
    public async Task Command_Should_SayThatTheSimulatorOfTheDatabaseDoesNotAnswer()
    {
        // What a simulator leaves behind when it is killed: its endpoint file names an address where nothing listens any more.
        var simulator = await StartAsync();
        var address = simulator.Address;

        await simulator.DisposeAsync();
        await File.WriteAllTextAsync(database + ".endpoint", address.ToString(), Token);

        var stale = await runAsync(["waiting", "--database", database]);

        await File.WriteAllTextAsync(database + ".endpoint", "this is no address", Token);

        var unreadable = await runAsync(["waiting", "--database", database]);

        stale.Code.Should().Be(SimulatorCommandLine.Failed);
        stale.Error.Should().Be($"No simulator answers at {address}.\n");
        unreadable.Code.Should().Be(SimulatorCommandLine.Failed);
        unreadable.Error.Should().StartWith("No simulator serves the database");
    }

    [Fact]
    public async Task Serve_Should_RunASimulator_ThatAResponderAnswersThroughTheCommands()
    {
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(Token);
        StringWriter served = new();
        var serving = SimulatorCommandLine.RunAsync(
            ["serve", "--port", "0", "--database", database, "--run", "served", "--answer-wait", "120"],
            served,
            TextWriter.Null,
            TextReader.Null,
            PathOf("default.db"),
            stop.Token);
        var address = await addressOfAsync();
        using HttpClient http = new() { BaseAddress = new(address, "openai/v1/") };
        Providers.OpenAi.OpenAiLanguageModel model = new(http, new() { ApiKey = ProviderKey });

        // Nothing waits yet.
        (await runAsync(["waiting", "--database", database])).Output.Should().Be("0 request(s) wait for an answer.\n");
        (await runAsync(["next", "--database", database])).Output.Should().Be("No request waits for an answer.\n");

        // The agent calls its provider, and the responder reads the request and answers it.
        var call = model.CompleteAsync(request, Token);
        var next = await runAsync(["next", "--wait", "60", "--database", database]);
        var listed = await runAsync(["waiting", "--address", address.ToString()]);

        next.Code.Should().Be(SimulatorCommandLine.Succeeded);
        next.Output.Should().Be(
            """
            Request 1: call 1 of the run 'served' to 'openai', model 'gpt-4o', 8 + 0 tokens, waiting.
            The caller expects a complete answer.
            The conversation has 2 message(s):

            [system]
            You are an agent.

            [user]
            List the files.

            """.ReplaceLineEndings("\n"));
        listed.Output.Should().Be("Request 1: call 1 of the run 'served' to 'openai', model 'gpt-4o', 8 + 0 tokens, waiting.\n1 request(s) wait for an answer.\n");

        var answered = await runAsync(["answer", "1", "--text", "list_directory", "--database", database]);

        answered.Should().Be((SimulatorCommandLine.Succeeded, "Request 1 has its answer.\n", string.Empty));
        (await call).Content.Should().Be("list_directory");

        // The next request of the conversation is shown as what it adds, and in full when that is asked for.
        var second = model.CompleteAsync(request with { Messages = [.. request.Messages, new(ChatRole.Assistant, "list_directory"), new(ChatRole.User, "a.txt")] }, Token);
        var added = await runAsync(["next", "--wait", "60", "--database", database]);
        var full = await runAsync(["show", "2", "--full", "--database", database]);

        added.Output.Should().Contain("The request extends call 1 of the run by 2 of its 4 message(s):\n\n[assistant]\nlist_directory\n\n[user]\na.txt\n")
            .And.NotContain("You are an agent.");
        full.Output.Should().Contain("The conversation has 4 message(s):\n\n[system]\nYou are an agent.\n");

        // The answer comes from the standard input when it is not given in another way.
        (await runAsync(["answer", "2", "--database", database], input: "One file.")).Code.Should().Be(SimulatorCommandLine.Succeeded);
        (await second).Content.Should().Be("One file.");
        (await runAsync(["show", "2", "--database", database])).Output.Should().EndWith("\n[answer: Stop]\nOne file.\n");

        // What the store holds, and the run as a recording.
        var runs = await runAsync(["runs", "--database", database]);
        var exchanges = await runAsync(["runs", "served", "--database", database]);
        var exported = await runAsync(["export", "served", "--database", database]);
        var written = await runAsync(["export", "served", "--output", PathOf("served.json"), "--database", database]);

        runs.Output.Should().Be("Run 'served' (responder): 2 exchange(s), 0 waiting, 0 departure(s). This is the current run.\n");
        exchanges.Output.Should().Be(
            """
            Request 1: call 1 of the run 'served' to 'openai', model 'gpt-4o', 8 + 4 tokens, answered by 'responder'.
            Request 2: call 2 of the run 'served' to 'openai', model 'gpt-4o', 13 + 3 tokens, answered by 'responder'.

            """.ReplaceLineEndings("\n"));
        Recording.Parse(exported.Output).Exchanges.Should().HaveCount(2);
        written.Output.Should().Be($"The run 'served' with 2 exchange(s) was written to '{PathOf("served.json")}'.\n");
        (await File.ReadAllTextAsync(PathOf("served.json"), Token)).Should().Be(exported.Output);

        // The recording comes back as a run of its own, and a new run replays it.
        var imported = await runAsync(["import", PathOf("served.json"), "--as", "kept", "--database", database]);
        var replaying = await runAsync(["run", "again", "--replay", "kept", "--strict", "--database", database]);

        imported.Output.Should().Be("The recording was stored as the run 'kept' with 2 exchange(s).\n");
        replaying.Output.Should().Be("Run 'again' (replay of 'kept', strict): 0 exchange(s), 0 waiting, 0 departure(s). This is the current run.\n");
        (await model.CompleteAsync(request, Token)).Content.Should().Be("list_directory");
        (await runAsync(["run", "--database", database])).Output.Should().MatchRegex("^Run 'run-[0-9-]+' \\(responder\\): 0 exchange\\(s\\)");

        // What the simulator cannot do is said, and the command fails.
        (await runAsync(["answer", "99", "--text", "x", "--database", database])).Should().Be((SimulatorCommandLine.Failed, string.Empty, "No request has the number 99.\n"));
        (await runAsync(["export", "nowhere", "--database", database])).Should().Be((SimulatorCommandLine.Failed, string.Empty, "No run has the name 'nowhere'.\n"));
        (await runAsync(["import", PathOf("missing.json"), "--database", database])).Code.Should().Be(SimulatorCommandLine.Failed);

        // The simulator stops when it is asked to, and leaves no endpoint file behind.
        await stop.CancelAsync();
        (await serving).Should().Be(SimulatorCommandLine.Succeeded);
        File.Exists(database + ".endpoint").Should().BeFalse();
        served.ToString().ReplaceLineEndings("\n").Should()
            .StartWith($"Run 'served' started. A responder answers its requests.\nThe provider simulator listens on {address} and keeps its exchanges in '{database}'.\n")
            .And.Contain($"  openai             {address}openai/v1/\n")
            .And.Contain($"  google             {address}google/v1beta/\n")
            .And.Contain("Press Ctrl+C to stop.\n")
            .And.Contain("Request 1: answered by 'responder' with about 4 tokens.\n")
            .And.EndWith("The provider simulator stopped.\n");
    }

    [Fact]
    public async Task Serve_Should_AnswerFromARecordingFile()
    {
        var file = PathOf("script.json");

        new Recording { Run = "script", Exchanges = [new() { Answer = SimulatedAnswer.Of("from the file") }] }.Save(file);

        using var stop = CancellationTokenSource.CreateLinkedTokenSource(Token);
        var serving = SimulatorCommandLine.RunAsync(
            ["serve", "--port", "0", "--database", database, "--replay", file, "--strict", "--context-tokens", "1000", "--stream-delay", "1"],
            TextWriter.Null,
            TextWriter.Null,
            TextReader.Null,
            PathOf("default.db"),
            stop.Token);
        var address = await addressOfAsync();
        using HttpClient http = new() { BaseAddress = new(address, "openai/v1/") };
        Providers.OpenAi.OpenAiLanguageModel model = new(http, new() { ApiKey = ProviderKey });

        (await model.CompleteAsync(request, Token)).Content.Should().Be("from the file");

        var beyond = () => model.CompleteAsync(request, Token);

        (await beyond.Should().ThrowAsync<LanguageModelException>()).Which.StatusCode.Should().Be(400);
        (await runAsync(["runs", "--database", database])).Output.Should().StartWith("Run 'script' (recording): 1 exchange(s), 0 waiting, 0 departure(s).\nRun 'run-");
        await stop.CancelAsync();
        (await serving).Should().Be(SimulatorCommandLine.Succeeded);
    }

    [Fact]
    public async Task Serve_Should_Fail_When_TheSimulatorCannotStart()
    {
        var running = await StartAsync();
        var broken = PathOf("broken.json");

        await File.WriteAllTextAsync(broken, "{ broken", Token);

        var sameDatabase = await runAsync(["serve", "--port", "0", "--database", database]);
        var samePort = await runAsync(["serve", "--port", $"{running.Address.Port}", "--database", PathOf("second.db")]);
        var noRecording = await runAsync(["serve", "--port", "0", "--database", PathOf("third.db"), "--replay", PathOf("missing.json")]);
        var badRecording = await runAsync(["serve", "--port", "0", "--database", PathOf("third.db"), "--replay", broken]);
        var badWait = await runAsync(["serve", "--port", "0", "--database", PathOf("third.db"), "--answer-wait", "0"]);

        sameDatabase.Should().Be((SimulatorCommandLine.Failed, string.Empty, $"The database '{database}' cannot be used. Another simulator uses it.\n"));
        samePort.Code.Should().Be(SimulatorCommandLine.Failed);
        samePort.Error.Should().StartWith($"The simulator cannot listen on the port {running.Address.Port}. ");
        noRecording.Code.Should().Be(SimulatorCommandLine.Failed);
        noRecording.Error.Should().Contain("missing.json");
        badRecording.Code.Should().Be(SimulatorCommandLine.Failed);
        badRecording.Error.Should().StartWith("The recording cannot be read: ");
        badWait.Should().Be((SimulatorCommandLine.Failed, string.Empty, "The wait for an answer is longer than zero and at most a day.\n"));
        File.Exists(PathOf("third.db")).Should().BeFalse();
    }

    [Fact]
    public void OptionsOf_Should_ReadTheSettingsOfTheSimulator()
    {
        StringWriter output = new();
        var file = PathOf("script.json");

        Recording.OfAnswers(SimulatedAnswer.Of("a")).Save(file);

        var defaults = SimulatorCommandLine.OptionsOf(CommandArguments.Parse([], [], []), output, PathOf("default.db"));
        var given = SimulatorCommandLine.OptionsOf(
            CommandArguments.Parse(
                ["--port", "9000", "--database", database, "--run", "named", "--replay", file, "--strict", "--answer-wait", "45", "--context-tokens", "8000", "--stream-delay", "30"],
                ["--port", "--database", "--run", "--replay", "--answer-wait", "--context-tokens", "--stream-delay"],
                ["--strict"]),
            output,
            PathOf("default.db"));

        defaults.Should().BeEquivalentTo(new SimulatorOptions { DatabasePath = PathOf("default.db"), Output = output });
        defaults.Port.Should().Be(SimulatorOptions.DefaultPort);
        defaults.AnswerWait.Should().Be(SimulatorOptions.DefaultAnswerWait);
        given.Port.Should().Be(9000);
        given.DatabasePath.Should().Be(database);
        given.RunName.Should().Be("named");
        given.Replay!.Exchanges.Should().ContainSingle();
        given.Strict.Should().BeTrue();
        given.AnswerWait.Should().Be(TimeSpan.FromSeconds(45));
        given.ContextTokens.Should().Be(8000);
        given.StreamDelay.Should().Be(TimeSpan.FromMilliseconds(30));
        given.Output.Should().BeSameAs(output);
    }

    [Fact]
    public async Task AnswerOfAsync_Should_ReadAnAnswerFromTheOptions()
    {
        string[] options = ["--text", "--file", "--finish", "--delay", "--fail", "--status", "--retry-after", "--message", "--after-chunks"];
        var file = PathOf("answer.txt");

        await File.WriteAllTextAsync(file, "from a file\nwith two lines", Token);

        Task<SimulatedAnswer> read(string[] arguments, string input = "") =>
            SimulatorCommandLine.AnswerOfAsync(CommandArguments.Parse(arguments, options, []), new StringReader(input), Token);

        (await read(["--text", "given"])).Should().Be(SimulatedAnswer.Of("given"));
        (await read(["--file", file, "--finish", "length", "--delay", "40"]))
            .Should().Be(new SimulatedAnswer { Text = "from a file\nwith two lines", Finish = AnswerFinish.Length, DelayMilliseconds = 40 });
        (await read(["--text", "wins", "--file", PathOf("missing.txt"), "--finish", "filter"])).Should().Be(SimulatedAnswer.Of("wins", AnswerFinish.Filter));
        (await read([], input: "typed\nin")).Should().Be(SimulatedAnswer.Of("typed\nin"));
        (await read(["--fail", "status", "--status", "429", "--retry-after", "3", "--message", "Slow down."], input: "not read"))
            .Should().Be(new SimulatedAnswer { Failure = new() { Kind = FailureKind.Status, Status = 429, RetryAfterSeconds = 3, Message = "Slow down." } });
        (await read(["--fail", "disconnect", "--text", "partial", "--after-chunks", "2"]))
            .Should().Be(new SimulatedAnswer { Text = "partial", Failure = new() { Kind = FailureKind.Disconnect, AfterChunks = 2 } });
        (await read(["--fail", "too-long"])).Should().Be(SimulatedAnswer.Failing(FailureKind.TooLong));
        (await read(["--fail", "unreadable"])).Should().Be(SimulatedAnswer.Failing(FailureKind.Unreadable));
    }

    [Fact]
    public async Task Answer_Should_FailACall_AndReadItsTextFromAFile()
    {
        var simulator = await StartAsync(Options with { StreamChunkCharacters = 4 });
        var model = ModelOf(simulator, ProviderProfile.Anthropic);
        var file = PathOf("answer.txt");

        await File.WriteAllTextAsync(file, "From a file.", Token);

        var failing = () => model.CompleteAsync(request, Token);
        var failed = failing.Should().ThrowAsync<LanguageModelException>();

        await waitForRequestAsync(simulator);
        (await runAsync(["answer", "1", "--fail", "status", "--status", "429", "--retry-after", "9", "--message", "Slow down.", "--database", database])).Code.Should().Be(0);

        var failure = (await failed).Which;

        failure.StatusCode.Should().Be(429);
        failure.RetryAfter.Should().Be(TimeSpan.FromSeconds(9));

        var call = model.CompleteAsync(request, Token);

        await waitForRequestAsync(simulator);
        (await runAsync(["answer", "2", "--file", file, "--address", simulator.Address.ToString()])).Code.Should().Be(0);
        (await call).Content.Should().Be("From a file.");
        (await runAsync(["show", "1", "--database", database])).Output.Should().Contain("\n[answer: failure 'Status' 429]\n");
    }

    [Fact]
    public async Task NextAndShow_Should_WriteWhatTheyShowToAFile_WhenOneIsNamed()
    {
        // The instructions of an agent are longer than what the tool of an assistant shows, so a responder reads a request from a file.
        var simulator = await StartAsync(Options with { RunName = "written" });
        var model = ModelOf(simulator, ProviderProfile.OpenAi);
        var file = PathOf("request.txt");

        // Nothing waits yet, and the file says so: whoever reads the file does not take an old request for a new one.
        var nothing = await runAsync(["next", "--output", file, "--database", database]);

        nothing.Should().Be((SimulatorCommandLine.Succeeded, "No request waits for an answer.\n", string.Empty));
        (await File.ReadAllTextAsync(file, Token)).Should().Be("No request waits for an answer.\n");

        var call = model.CompleteAsync(request, Token);
        var next = await runAsync(["next", "--wait", "60", "--output", file, "--database", database]);

        next.Should().Be((SimulatorCommandLine.Succeeded, $"Request 1 was written to '{file}'.\n", string.Empty));
        (await File.ReadAllBytesAsync(file, Token)).Should().StartWith("Request 1: call 1"u8.ToArray(), "the file starts with its text and with no mark");
        (await File.ReadAllTextAsync(file, Token)).Should().Be(
            "Request 1: call 1 of the run 'written' to 'openai', model 'gpt-4o', 8 + 0 tokens, waiting.\n"
            + "The caller expects a complete answer.\n"
            + "The conversation has 2 message(s):\n\n[system]\nYou are an agent.\n\n[user]\nList the files.\n");

        (await runAsync(["answer", "1", "--text", "list_directory", "--database", database])).Code.Should().Be(SimulatorCommandLine.Succeeded);
        (await call).Content.Should().Be("list_directory");

        // The command that shows a request writes it in the same way, with its answer.
        var shown = await runAsync(["show", "1", "--full", "--output", file, "--address", simulator.Address.ToString()]);

        shown.Output.Should().Be($"Request 1 was written to '{file}'.\n");
        (await File.ReadAllTextAsync(file, Token)).Should().EndWith("[user]\nList the files.\n\n[answer: Stop]\nlist_directory\n");

        // A file that cannot be written fails the command with the reason.
        var unwritable = await runAsync(["show", "1", "--output", Path.Combine(PathOf("missing"), "request.txt"), "--database", database]);

        unwritable.Code.Should().Be(SimulatorCommandLine.Failed);
        unwritable.Error.Should().Contain("missing");
    }

    [Fact]
    public async Task Program_Should_ReportACommandLineThatItCannotRead()
    {
        // Without a command the program writes only to the standard error, which nothing else in a test run reads.
        var actual = await Program.Main([]);

        actual.Should().Be(SimulatorCommandLine.Misused);
    }

    private async Task<(int Code, string Output, string Error)> runAsync(string[] arguments, string input = "")
    {
        StringWriter output = new();
        StringWriter error = new();
        var code = await SimulatorCommandLine.RunAsync(arguments, output, error, new StringReader(input), PathOf("default.db"), Token);

        return (code, output.ToString().ReplaceLineEndings("\n"), error.ToString().ReplaceLineEndings("\n"));
    }

    /// <returns>The address of the simulator that the command serve started, as soon as it wrote it next to its database.</returns>
    private async Task<Uri> addressOfAsync()
    {
        while (true)
        {
            if (File.Exists(database + ".endpoint") && Uri.TryCreate(await File.ReadAllTextAsync(database + ".endpoint", Token), UriKind.Absolute, out var address))
            {
                return address;
            }

            await Task.Delay(20, Token);
        }
    }

    private static async Task waitForRequestAsync(SimulatorHost simulator)
    {
        using var client = simulator.CreateClient();

        (await client.NextAsync(TimeSpan.FromSeconds(60), Token)).Should().NotBeNull();
    }
}
