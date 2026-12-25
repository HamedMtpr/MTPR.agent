using System.Diagnostics;
using System.Text.Json;
using MTPR.Agent.Evaluation.CommandLine;
using MTPR.Agent.Evaluation.Results;
using MTPR.Agent.ProviderSimulator.Models;
using MTPR.Agent.ProviderSimulator.Recordings;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Evaluation.Tests;

/// <summary>
/// Base of the tests that need files. Every test has a directory of its own, which is removed at its end.
/// </summary>
public abstract class EvaluationTest : IntegrationTest, IDisposable
{
    /// <summary>
    /// The settings that the scenarios of a test share: the agent changes files without asking, and builds and tests without asking.
    /// </summary>
    protected const string SharedSettings = """
        {
          "maxIterations": 12,
          "permissions": {
            "mode": "acceptEdits",
            "rules": [
              { "tool": "build_project", "decision": "allow" },
              { "tool": "run_tests", "decision": "allow" },
              { "tool": "evaluate_project", "decision": "allow" }
            ]
          }
        }
        """;

    protected EvaluationTest()
    {
        Root = Path.Combine(Path.GetTempPath(), "mtpr-eval-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Root);
    }

    protected static CancellationToken Token => TestContext.Current.CancellationToken;

    protected string Root { get; }

    /// <summary>
    /// Gets the directory of the scenarios of the test.
    /// </summary>
    protected string Scenarios => PathOf("scenarios");

    /// <summary>
    /// Gets the directory that receives the runs of the test.
    /// </summary>
    protected string Runs => PathOf("runs");

    public void Dispose()
    {
        // Git marks its objects as read-only, which keeps Windows from deleting them.
        foreach (var file in Directory.EnumerateFiles(Root, "*", SearchOption.AllDirectories))
        {
            File.SetAttributes(file, FileAttributes.Normal);
        }

        TestDirectory.Delete(Root);
        GC.SuppressFinalize(this);
    }

    /// <returns>A tool call as the model writes it.</returns>
    protected static string ToolCall(string name, string argumentsJson = "{}") =>
        $"```tool_call\n{{\"name\":\"{name}\",\"arguments\":{argumentsJson}}}\n```";

    protected string PathOf(params string[] parts) => Path.Combine([Root, .. parts]);

    /// <summary>
    /// Writes a file below the directory of the test.
    /// </summary>
    /// <returns>The full path of the file.</returns>
    protected string Write(string relativePath, string content)
    {
        var path = PathOf(relativePath.Split('/'));

        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);

        return path;
    }

    /// <summary>
    /// Writes a scenario with the files of its workspace.
    /// </summary>
    /// <returns>The directory of the scenario.</returns>
    protected string WriteScenario(string name, string json, params (string Path, string Content)[] workspace)
    {
        Write($"scenarios/{name}/scenario.json", json);
        Directory.CreateDirectory(PathOf("scenarios", name, "workspace"));

        foreach (var (path, content) in workspace)
        {
            Write($"scenarios/{name}/workspace/{path}", content);
        }

        return PathOf("scenarios", name);
    }

    /// <summary>
    /// Writes a script: a recording that answers the model calls of a run in their order.
    /// </summary>
    /// <returns>The path of the recording.</returns>
    protected string WriteScript(string name, params string[] answers)
    {
        var path = PathOf("scripts", name + ".json");

        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        Recording.OfAnswers([.. answers.Select(answer => SimulatedAnswer.Of(answer))]).Save(path);

        return path;
    }

    /// <returns>The environment of a command of the test: the directory of the test, and only the given variables.</returns>
    private protected EvaluationEnvironment EnvironmentOf(params (string Name, string Value)[] variables) =>
        new(Root, PathOf("data"), variables.ToDictionary(variable => variable.Name, variable => variable.Value), TimeProvider.System);

    /// <summary>
    /// Runs a command of the evaluation as the program does.
    /// </summary>
    protected Task<CommandOutcome> RunAsync(params string[] arguments) => RunAsync(EnvironmentOf(), arguments);

    /// <summary>
    /// Runs a command of the evaluation in an environment.
    /// </summary>
    private protected static Task<CommandOutcome> RunAsync(EvaluationEnvironment environment, params string[] arguments) =>
        RunAsync(environment, Token, arguments);

    /// <summary>
    /// Runs a command of the evaluation that the test can stop.
    /// </summary>
    private protected static async Task<CommandOutcome> RunAsync(EvaluationEnvironment environment, CancellationToken cancellationToken, params string[] arguments)
    {
        using StringWriter output = new();
        using StringWriter error = new();
        var code = await EvaluationCommandLine.RunAsync(arguments, output, error, environment, cancellationToken);

        return new(code, output.ToString(), error.ToString());
    }

    /// <summary>
    /// Runs a command with the program itself, in a process of its own, as a developer starts it in a console.
    /// A process that is started like this has a console with the code page of its system, which a command inside the test process has not.
    /// </summary>
    protected static async Task<CommandOutcome> RunProgramAsync(params string[] arguments)
    {
        ProcessStartInfo start = new("dotnet")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };

        start.ArgumentList.Add(Path.Combine(AppContext.BaseDirectory, "MTPR.Agent.Evaluation.dll"));

        foreach (var argument in arguments)
        {
            start.ArgumentList.Add(argument);
        }

        using var process = Process.Start(start)!;
        var output = process.StandardOutput.ReadToEndAsync(Token);
        var error = process.StandardError.ReadToEndAsync(Token);

        await process.WaitForExitAsync(Token);

        return new(process.ExitCode, await output, await error);
    }

    /// <returns>The result that a run wrote.</returns>
    private protected RunResult ResultOf(string run) => RunResult.Load(Path.Combine(Runs, run, RunResult.FileName));

    /// <returns>
    /// The address of the simulator of a command that runs, which a responder finds in the file that the simulator writes next to its database.
    /// </returns>
    protected async Task<Uri> AddressOfSimulatorAsync()
    {
        var file = PathOf("runs", "simulator.db.endpoint");

        for (var attempt = 0; attempt < 600; attempt++)
        {
            if (File.Exists(file) && Uri.TryCreate(await File.ReadAllTextAsync(file, Token), UriKind.Absolute, out var address))
            {
                return address;
            }

            await Task.Delay(100, Token);
        }

        throw new TimeoutException("The simulator of the command did not start.");
    }

    /// <returns>The options of the command <c>run</c> that let the runs work in a session of the agent service, or in one of this process.</returns>
    protected static string[] Through(bool service) => service ? ["--through-service"] : [];

    /// <returns>The lines of a file of JSON objects.</returns>
    protected static List<JsonElement> JsonLinesOf(string path) =>
        [.. File.ReadAllLines(path).Where(line => line.Length > 0).Select(line => JsonElement.Parse(line))];

    /// <summary>
    /// What a command returned and wrote.
    /// </summary>
    protected sealed record CommandOutcome(int Code, string Output, string Error);
}
