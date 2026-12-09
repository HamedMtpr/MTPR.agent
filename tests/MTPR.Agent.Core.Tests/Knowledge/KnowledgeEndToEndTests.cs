using System.Text.Json;
using System.Xml.Linq;
using MTPR.Agent.Core.Factories;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Models.Agents;
using MTPR.Agent.Core.Options;
using MTPR.Agent.Core.Policies;
using MTPR.Agent.Core.Runners;
using MTPR.Agent.Core.Tests.TestDoubles;
using MTPR.Agent.Core.Tests.Tools;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Knowledge;

/// <summary>
/// Runs the coding agent, as it is assembled in production, on a real project with the knowledge of its workspace,
/// and starts a second agent that knows the workspace only through what the first one left behind.
/// Only the language model is scripted.
/// </summary>
[Trait("Category", "EndToEnd")]
public sealed partial class KnowledgeEndToEndTests : WorkspaceTestBase, IDisposable
{
    private const string testTarget = """{"target":"tests/App.Tests.csproj"}""";

    private string workspace => PathOf("workspace");

    private string memoryFile => PathOf(Path.Combine("state", "memory.json"));

    public new void Dispose()
    {
        var gitDirectory = Path.Combine(workspace, ".git");

        if (Directory.Exists(gitDirectory))
        {
            foreach (var file in Directory.EnumerateFiles(gitDirectory, "*", SearchOption.AllDirectories))
            {
                File.SetAttributes(file, FileAttributes.Normal);
            }
        }

        base.Dispose();
    }

    [Fact]
    [Trait("Category", "RealDotnet")]
    public async Task Agent_FindsCodeThroughTheIndexes_AndTheNextRunStartsWithWhatWasLearned()
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        timeout.CancelAfter(TestTimeLimits.RealDotnet);
        var token = timeout.Token;
        var commands = new ProcessCommandRunner();
        await createWorkspaceAsync(commands, token);

        const string task = "Add a Subtract operation to the calculator.";
        const string note = "Every operation of Calculator is a static method and has a test in tests/CalculatorTests.cs.";
        var approval = new StubApprovalService(approved: true);
        var logger = new SpyAgentLogger();
        var policy = new CommandAllowListPolicy(["git", "dotnet"]);
        var time = new FixedTimeProvider(KnowledgeTestData.Today);
        var knowledgeOptions = new KnowledgeOptions(memoryFile: memoryFile, retrieveKnowledgeForTask: true, timeProvider: time);

        // The scripted author searches the code by a description, changes it, looks the change up in the index, verifies and reviews it,
        // and leaves a note before it completes the task. The review invokes the independent reviewer on the same model,
        // so the eighth response is the answer of the reviewer.
        var model = new StubLanguageModel(
            respond(toolCall("search_code", """{"query":"adding two numbers"}""")),
            respond(toolCall("write_file", JsonSerializer.Serialize(new { path = "src/Calculator.cs", content = calculatorWithSubtract }))),
            respond(toolCall("write_file", JsonSerializer.Serialize(new { path = "tests/CalculatorTests.cs", content = calculatorTestsWithSubtract }))),
            respond(toolCall("find_symbols", """{"query":"Subtract"}""")),
            respond(toolCall("build_project", testTarget)),
            respond(toolCall("run_tests", testTarget)),
            respond(toolCall("review_code", "{}")),
            respond("""{"complete":true,"issues":[]}"""),
            respond(toolCall("remember", JsonSerializer.Serialize(new { title = "Calculator operations", content = note }))),
            respond(toolCall("complete_task", "{}")),
            respond("Subtract was added and verified."));

        // The host creates the knowledge of the workspace and composes the agent with it.
        var knowledge = WorkspaceKnowledgeFactory.Create(workspace, knowledgeOptions, logger);
        var runner = AgentRunnerFactory.CreateForCoding(model, workspace, commands, policy, approval, logger, new AgentOptions("model"), knowledge: knowledge);

        var actual = await runner.RunAsync(new AgentTask(task), token);

        actual.Status.Should().Be(AgentStatus.Succeeded, actual.Summary);
        actual.Summary.Should().Be("Subtract was added and verified.");
        model.RequestCount.Should().Be(11);

        // The run starts with the structure of the workspace and with the documentation that matches the task. Nothing is remembered yet.
        var instructions = model.Conversations[0][0].Content.ReplaceLineEndings("\n");

        instructions.Should().Contain("Coding workflow.").And.Contain("- search_code:").And.Contain("- find_symbols:").And.Contain("- remember:");
        instructions.Should().Contain(
            """
            ## Architecture
            Projects, dependencies first:
            - App (library, net10.0) at src/App.csproj
            - App.Tests (test, net10.0) at tests/App.Tests.csproj
              depends on: App
            """.ReplaceLineEndings("\n"));
        instructions.Should().Contain(
            "## Documentation: docs/conventions.md > Conventions > Operations\nEvery operation of the calculator is a static method with a test of its own.");
        instructions.Should().NotContain("## Memory");

        // A description finds the declaration, and the index knows the change of the agent in the same run.
        model.Conversations[1][^1].Content.Should().Contain("src/Calculator.cs:11: method App.Calculator.Add");
        model.Conversations[4][^1].Content.Should().Contain("src/Calculator.cs:16: method App.Calculator.Subtract");

        // The note is stored outside the workspace, so it is no change: the review stays valid and the task completes.
        model.Conversations[8][^1].Content.Should().Contain("Code Review Report").And.NotContain("Review incomplete");
        model.Conversations[9][^1].Content.Should().Contain("Remembered: Calculator operations");
        model.Conversations[10][^1].Content.Should().Contain("All completion criteria are met");
        logger.Events.Select(agentEvent => agentEvent.Kind).Should()
            .Contain(AgentEventKind.KnowledgeContextProvided)
            .And.EndWith([AgentEventKind.RunCompleted, AgentEventKind.MemoryStored]);

        // A later agent is a new process: it has the memory file and nothing else of the first run.
        time.Now = KnowledgeTestData.Today.AddDays(1);
        var laterModel = new StubLanguageModel(
            respond(toolCall("recall", """{"query":"calculator operations"}""")),
            respond("Multiply still has to be added."));
        var laterRunner = AgentRunnerFactory.CreateForCoding(
            laterModel,
            workspace,
            commands,
            policy,
            approval,
            logger,
            new AgentOptions("model", maxIterations: 2),
            knowledge: WorkspaceKnowledgeFactory.Create(workspace, knowledgeOptions, logger));

        var later = await laterRunner.RunAsync(new AgentTask("Add a Multiply operation to the calculator."), token);

        // It starts with the outcome of the earlier run and with the note, and it sees the code as the earlier run left it.
        var laterInstructions = laterModel.Conversations[0][0].Content.ReplaceLineEndings("\n");

        laterInstructions.Should().Contain("## Memory\n");
        laterInstructions.Should().Contain($"[2026-12-07 run] {task}\nSucceeded: Subtract was added and verified.");
        laterInstructions.Should().Contain($"[2026-12-07 note] Calculator operations\n{note}");
        laterModel.Conversations[1][^1].Content.Should().Contain("[2026-12-07 note] Calculator operations");

        // A run that does not complete its task is remembered as well.
        later.Status.Should().Be(AgentStatus.IterationLimitReached);
        (await File.ReadAllTextAsync(memoryFile, token)).Should()
            .Contain("Add a Multiply operation to the calculator.")
            .And.Contain("IterationLimitReached: Stopped after 2 iterations without completing the task.");
    }

    private static LanguageModelResponse respond(string content) =>
        new(content, FinishReason.Stop, new TokenUsage(1, 1));

    private static string toolCall(string name, string argumentsJson) =>
        $"```tool_call\n{{\"name\":\"{name}\",\"arguments\":{argumentsJson}}}\n```";

    private async Task createWorkspaceAsync(ProcessCommandRunner commands, CancellationToken token)
    {
        var packages = Environment.GetEnvironmentVariable("NUGET_PACKAGES");

        if (string.IsNullOrWhiteSpace(packages))
        {
            packages = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".nuget", "packages");
        }

        var config = new XDocument(new XElement("configuration", new XElement("packageSources", new XElement("clear"),
            new XElement("add", new XAttribute("key", "cache"), new XAttribute("value", packages))),
            new XElement("auditSources", new XElement("clear"))));

        await writeAsync("NuGet.Config", config.ToString(), token);
        await writeAsync(".gitignore", "bin/\nobj/\nTestResults/\n", token);
        await writeAsync("docs/conventions.md", conventions, token);
        await writeAsync("src/App.csproj", libraryProject, token);
        await writeAsync("src/Calculator.cs", calculator, token);
        await writeAsync("tests/App.Tests.csproj", testProject, token);
        await writeAsync("tests/CalculatorTests.cs", calculatorTests, token);

        foreach (var arguments in new[] { new[] { "init" }, ["config", "user.email", "test@example.invalid"], ["config", "user.name", "Test"], ["add", "."], ["commit", "-m", "baseline"] })
        {
            var result = await commands.RunAsync("git", arguments, workspace, token);

            result.ExitCode.Should().Be(0, result.Output);
        }
    }

    private async Task writeAsync(string relativePath, string content, CancellationToken token)
    {
        var path = Path.Combine(workspace, relativePath);

        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await File.WriteAllTextAsync(path, content, token);
    }
}
