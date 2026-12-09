using System.Xml.Linq;
using MTPR.Agent.Core.Abstractions.Extensions;
using MTPR.Agent.Core.Factories;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Models.Agents;
using MTPR.Agent.Core.Models.Extensions;
using MTPR.Agent.Core.Options;
using MTPR.Agent.Core.Parsers;
using MTPR.Agent.Core.Policies;
using MTPR.Agent.Core.Runners;
using MTPR.Agent.Core.Tests.TestDoubles;
using MTPR.Agent.Core.Tests.Tools;
using MTPR.Agent.Core.Validators;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Extensions;

/// <summary>
/// Builds an extension outside this solution with the real SDK, installs it, and runs the coding agent as it is assembled in production.
/// Only the language model is scripted.
/// </summary>
[Trait("Category", "EndToEnd")]
public sealed partial class ExtensionEndToEndTests : WorkspaceTestBase, IDisposable
{
    private const string testTarget = """{"target":"tests/App.Tests.csproj"}""";

    private string workspace => PathOf("workspace");

    private string extensions => PathOf("extensions");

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
    public async Task SeparatelyBuiltExtension_GeneratesCode_ThatTheAgentVerifiesAndReviewsBeforeCompletion()
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        timeout.CancelAfter(TestTimeLimits.RealDotnet);
        var token = timeout.Token;
        var commands = new ProcessCommandRunner();
        await createWorkspaceAsync(commands, token);
        await buildAndInstallExtensionAsync(commands, token);

        const string task = "Add a Subtract operation to the calculator.";
        var approval = new RecordingApprovalService();
        var logger = new SpyAgentLogger();
        var policy = new CommandAllowListPolicy(["git", "dotnet"]);
        var options = new AgentOptions("model");
        var configuration = new ExtensionConfigurationParser(new JsonSchemaValidator())
            .Parse("""{ "extensions": { "codegen": { "settings": { "className": "Calculator" } } } }""");

        // The scripted author verifies the workspace, lets the extension generate the operation, and tries to complete too early.
        // The review invokes the independent reviewer on the same model, so the seventh response is the answer of the reviewer.
        var model = new StubLanguageModel(
            respond(toolCall("build_project", testTarget)),
            respond(toolCall("codegen__add_operation", """{"name":"Subtract","symbol":"-"}""")),
            respond(toolCall("complete_task", "{}")),
            respond(toolCall("build_project", testTarget)),
            respond(toolCall("run_tests", testTarget)),
            respond(toolCall("review_code", "{}")),
            respond("""{"complete":true,"issues":[]}"""),
            respond(toolCall("complete_task", "{}")),
            respond("Subtract was generated and verified."));

        // The host starts the installed extensions and composes the agent with them. Nothing in the core names the extension.
        var manager = ExtensionManagerFactory.Create(new ExtensionOptions([extensions], configuration), logger);
        await manager.ActivateAsync(new ExtensionServices(workspace, commands, policy, approval), token);
        var runner = AgentRunnerFactory.CreateForCoding(model, workspace, commands, policy, approval, logger, options, manager);

        var actual = await runner.RunAsync(new AgentTask(task), token);

        actual.Status.Should().Be(AgentStatus.Succeeded, actual.Summary);
        actual.Summary.Should().Be("Subtract was generated and verified.");
        model.RequestCount.Should().Be(9);
        manager.Extensions.Should().BeEquivalentTo(
        [
            new ExtensionStatus(
                "codegen",
                "1.0.0",
                Path.Combine(extensions, "codegen"),
                ExtensionState.Active,
                "Activated with 1 tool(s) and 1 context provider(s).",
                ["codegen__add_operation"])
        ]);

        // The model learns about the tool and the knowledge of the extension from its instructions.
        var instructions = model.Conversations[0][0].Content;

        instructions.Should().Contain("- codegen__add_operation: Generates an operation of the calculator together with its test.");
        instructions.Should().Contain("Coding workflow.");
        instructions.Should().Contain("## codegen: Conventions").And.Contain("Call codegen__add_operation to add an operation to Calculator");
        logger.Events.Select(agentEvent => agentEvent.Kind).Should()
            .Contain(AgentEventKind.ExtensionActivated)
            .And.Contain(AgentEventKind.ExtensionContextProvided);

        // The extension asked the user before it changed files, and the request names the extension.
        model.Conversations[1][^1].Content.Should().Contain("status=\"Succeeded\"");
        model.Conversations[2][^1].Content.Should().Contain("Generated 'Subtract' in src/Calculator.cs and its test in tests/CalculatorTests.cs.");
        approval.Requests.Should().Contain(("codegen__add_operation", "Extension 'codegen': Generate the operation 'Subtract' in 'Calculator'."));
        (await File.ReadAllTextAsync(Path.Combine(workspace, "src", "Calculator.cs"), token))
            .Should().Contain("public static int Subtract(int a, int b) => a - b;");

        // The change of the extension discarded the earlier build, so completion is rejected until the change is verified and reviewed.
        model.Conversations[3][^1].Content.Should()
            .Contain("The build must pass after the last change (current state: NotRun).")
            .And.Contain("must be reviewed before completion");

        // The independent reviewer sees the generated code, and the complete review of the tested change opens the gate.
        var review = model.Conversations[6];

        review.Should().HaveCount(2);
        review[1].Content.Should().Contain(task).And.Contain("Subtract").And.Contain("Current-run coverage");
        model.Conversations[7][^1].Content.Should().Contain("Code Review Report").And.NotContain("Review incomplete");
        model.Conversations[8][^1].Content.Should().Contain("All completion criteria are met");

        // Stopping the extensions withdraws the tool from the agent.
        await manager.DisposeAsync();
        manager.Extensions.Should().ContainSingle().Which.State.Should().Be(ExtensionState.Deactivated);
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

        await writeAsync(workspace, "NuGet.Config", config.ToString(), token);
        await writeAsync(workspace, ".gitignore", "bin/\nobj/\nTestResults/\n", token);
        await writeAsync(workspace, "src/App.csproj", libraryProject, token);
        await writeAsync(workspace, "src/Calculator.cs", "public static class Calculator { public static int Add(int a, int b) => a + b; }", token);
        await writeAsync(workspace, "tests/App.Tests.csproj", testProject, token);
        await writeAsync(workspace, "tests/CalculatorTests.cs", "public class CalculatorTests { [Xunit.Fact] public void Adds() => Xunit.Assert.Equal(5, Calculator.Add(2, 3)); }", token);

        foreach (var arguments in new[] { new[] { "init" }, ["config", "user.email", "test@example.invalid"], ["config", "user.name", "Test"], ["add", "."], ["commit", "-m", "baseline"] })
        {
            var result = await commands.RunAsync("git", arguments, workspace, token);

            result.ExitCode.Should().Be(0, result.Output);
        }
    }

    /// <summary>
    /// Builds the extension the way a third party does: in a directory of its own, against the assembly of the extension API only.
    /// The build output is the installed extension.
    /// </summary>
    private async Task buildAndInstallExtensionAsync(ProcessCommandRunner commands, CancellationToken token)
    {
        var source = PathOf("extension-source");
        var installed = Path.Combine(extensions, "codegen");
        var extensionProject = extensionProjectTemplate.Replace("{ExtensionApi}", typeof(IAgentExtension).Assembly.Location, StringComparison.Ordinal);

        await writeAsync(source, "NuGet.Config", "<configuration><packageSources><clear /></packageSources><auditSources><clear /></auditSources></configuration>", token);
        await writeAsync(source, "Sample.Templates/Sample.Templates.csproj", libraryProject, token);
        await writeAsync(source, "Sample.Templates/OperationTemplate.cs", templateSource, token);
        await writeAsync(source, "Sample.CodeGeneration/Sample.CodeGeneration.csproj", extensionProject, token);
        await writeAsync(source, "Sample.CodeGeneration/CodeGenerationExtension.cs", extensionSource, token);

        var build = await commands.RunAsync(
            "dotnet",
            ["build", "Sample.CodeGeneration/Sample.CodeGeneration.csproj", "--nologo", "--configuration", "Release", "--output", installed],
            source,
            token);

        build.ExitCode.Should().Be(0, build.Output);
        await writeAsync(installed, ExtensionManifest.FileName, extensionManifest, token);

        // The extension brings its own library along, and the assembly of the extension API stays with the host.
        Directory.EnumerateFiles(installed, "*.dll").Select(Path.GetFileName)
            .Should().BeEquivalentTo("Sample.CodeGeneration.dll", "Sample.Templates.dll");
    }

    private static async Task writeAsync(string directory, string relativePath, string content, CancellationToken token)
    {
        var path = Path.Combine(directory, relativePath);

        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await File.WriteAllTextAsync(path, content, token);
    }
}
