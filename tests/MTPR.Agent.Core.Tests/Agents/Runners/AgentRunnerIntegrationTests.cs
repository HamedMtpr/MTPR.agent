using System.Text.Json;
using System.Xml.Linq;
using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Abstractions.Coding;
using MTPR.Agent.Core.Abstractions.Repositories;
using MTPR.Agent.Core.Builders;
using MTPR.Agent.Core.Executors;
using MTPR.Agent.Core.Formatters;
using MTPR.Agent.Core.Loggers;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Models.Agents;
using MTPR.Agent.Core.Models.Coding;
using MTPR.Agent.Core.Models.Repositories;
using MTPR.Agent.Core.Options;
using MTPR.Agent.Core.Parsers;
using MTPR.Agent.Core.Policies;
using MTPR.Agent.Core.Registries;
using MTPR.Agent.Core.Runners;
using MTPR.Agent.Core.Reviewers;
using MTPR.Agent.Core.Tests.TestDoubles;
using MTPR.Agent.Core.Tools;
using MTPR.Agent.Core.Validators;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Agents.Runners;

public sealed class AgentRunnerIntegrationTests : IntegrationTest, IDisposable
{
    private const string fileName = "hello.txt";
    private const string fileContent = "Hello from the agent";

    private const string sampleProject = """
        <Project Sdk="Microsoft.NET.Sdk">
          <PropertyGroup>
            <TargetFramework>net10.0</TargetFramework>
            <OutputType>Exe</OutputType>
            <ImplicitUsings>enable</ImplicitUsings>
            <Nullable>enable</Nullable>
          </PropertyGroup>
          <ItemGroup>
            <PackageReference Include="Microsoft.NET.Test.Sdk" Version="18.12.0" />
            <PackageReference Include="xunit.v3" Version="3.2.2" />
            <PackageReference Include="xunit.runner.visualstudio" Version="3.1.4" />
          </ItemGroup>
        </Project>
        """;

    private const string brokenSample = """
        public class CalculatorTests
        {
            [Xunit.Fact]
            public void Add_Should_ReturnSum() => Xunit.Assert.Equal(3, 1 + 2)
        }
        """;

    private const string fixedSample = """
        public class CalculatorTests
        {
            [Xunit.Fact]
            public void Add_Should_ReturnSum() => Xunit.Assert.Equal(3, 1 + 2);
        }
        """;

    private const string failingTestSample = """
        public class CalculatorTests
        {
            [Xunit.Fact]
            public void Add_Should_ReturnSum() => Xunit.Assert.Equal(4, 1 + 2);
        }
        """;

    private readonly string root = Path.Combine(Path.GetTempPath(), "mtpr-agent-" + Guid.NewGuid().ToString("N"));

    public AgentRunnerIntegrationTests() => Directory.CreateDirectory(root);

    [Fact]
    public async Task RunAsync_Should_CompleteMultiStepTask_When_RealToolsAreUsed()
    {
        var pathPolicy = new WorkspacePathPolicy(root);
        var approval = new StubApprovalService(approved: true);
        var registry = new ToolRegistry(
        [
            new WriteFileTool(pathPolicy, approval),
            new ReadFileTool(pathPolicy),
            new ListDirectoryTool(pathPolicy)
        ]);
        var model = new StubLanguageModel(
            respond(toolCall("write_file", $"{{\"path\":\"{fileName}\",\"content\":\"{fileContent}\"}}")),
            respond(toolCall("read_file", $"{{\"path\":\"{fileName}\"}}")),
            respond("The file was created and verified."));
        var runner = createRunner(registry, model, new StubCompletionCriteria(), new CodingSession());

        var actual = await runner.RunAsync(new AgentTask("Create hello.txt and verify it."), CancellationToken.None);

        actual.Status.Should().Be(AgentStatus.Succeeded);
        actual.Iterations.Should().Be(3);
        actual.Summary.Should().Be("The file was created and verified.");
        approval.RequestCount.Should().Be(1);
        model.RequestCount.Should().Be(3);
        (await File.ReadAllTextAsync(Path.Combine(root, fileName), TestContext.Current.CancellationToken)).Should().Be(fileContent);
    }

    [Fact]
    public async Task RunAsync_Should_RepairBuildError_When_CodingWorkflowRuns()
    {
        await File.WriteAllTextAsync(Path.Combine(root, "App.csproj"), "<Project />", TestContext.Current.CancellationToken);
        var pathPolicy = new WorkspacePathPolicy(root);
        var approval = new StubApprovalService(approved: true);
        var session = new CodingSession();
        var commands = new SequenceCommandRunner(
            new(1, "Program.cs(1,1): error CS1002: ; expected"),
            new(0, ""),
            new(0, "Passed! - Failed: 0, Passed: 1, Skipped: 0, Total: 1"));
        var registry = new ToolRegistry(
        [
            new ChangeTrackingTool(new WriteFileTool(pathPolicy, approval), session),
            new BuildProjectTool(pathPolicy, commands, approval, root, session, new BuildDiagnosticParser()),
            new RunTestsTool(
                pathPolicy,
                commands,
                approval,
                root,
                session,
                new TestFailureParser(),
                new BuildDiagnosticParser()),
            createReviewTool(session, root)
        ]);
        var model = new StubLanguageModel(
            respond(toolCall("write_file", """{"path":"Program.cs","content":"broken"}""")),
            respond(toolCall("build_project", "{}")),
            respond(toolCall("write_file", """{"path":"Program.cs","content":"fixed"}""")),
            respond(toolCall("build_project", "{}")),
            respond("Done too early."),
            respond(toolCall("run_tests", "{}")),
            respond(toolCall("review_code", "{}")),
            respond("Fixed and verified."));
        var evaluator = Substitute.For<ICompiledSourceEvaluator>();
        evaluator.EvaluateAsync(root, "App.csproj", Arg.Any<CancellationToken>()).Returns(new HashSet<string> { "Program.cs" });
        var runner = createRunner(registry, model, new VerifiedChangesCompletionCriteria(root, new SolutionParser(), new ProjectParser(), evaluator), session);

        var actual = await runner.RunAsync(new AgentTask("Create Program.cs."), CancellationToken.None);

        actual.Status.Should().Be(AgentStatus.Succeeded);
        actual.Summary.Should().Be("Fixed and verified.");
        session.Build.Should().Be(VerificationState.Passed);
        session.Tests.Should().Be(VerificationState.Passed);
        (await File.ReadAllTextAsync(Path.Combine(root, "Program.cs"), TestContext.Current.CancellationToken)).Should().Be("fixed");
    }

    [Fact]
    [Trait("Category", "RealDotnet")]
    public async Task RunAsync_Should_RepairProductionCode_When_IndependentAcceptanceTestFails()
    {
        var packagesPath = Environment.GetEnvironmentVariable("NUGET_PACKAGES");
        if (string.IsNullOrWhiteSpace(packagesPath))
        {
            packagesPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".nuget", "packages");
        }

        var nugetConfig = new XDocument(
            new XElement("configuration",
                new XElement("packageSources",
                    new XElement("clear"),
                    new XElement("add", new XAttribute("key", "local-cache"), new XAttribute("value", packagesPath))),
                new XElement("auditSources", new XElement("clear"))));
        const string acceptanceTest = """
            public class CalculatorAcceptanceTests
            {
                [Xunit.Fact]
                public void Add_Should_ReturnSum() => Xunit.Assert.Equal(3, Calculator.Add(1, 2));
            }
            """;
        await File.WriteAllTextAsync(Path.Combine(root, "NuGet.Config"), nugetConfig.ToString(), TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(Path.Combine(root, "Sample.Tests.csproj"), sampleProject, TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(Path.Combine(root, "CalculatorAcceptanceTests.cs"), acceptanceTest, TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(Path.Combine(root, "Calculator.cs"), "public static class Calculator { public static int Add(int left, int right) => left - right; }", TestContext.Current.CancellationToken);

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        timeout.CancelAfter(TimeSpan.FromMinutes(2));
        var pathPolicy = new WorkspacePathPolicy(root);
        var approval = new StubApprovalService(approved: true);
        var session = new CodingSession();
        var commands = new ProcessCommandRunner();
        var registry = new ToolRegistry(
        [
            new ChangeTrackingTool(new WriteFileTool(pathPolicy, approval), session),
            new BuildProjectTool(pathPolicy, commands, approval, root, session, new BuildDiagnosticParser()),
            new RunTestsTool(pathPolicy, commands, approval, root, session, new TestFailureParser(), new BuildDiagnosticParser()),
            createReviewTool(session, root)
        ]);
        const string target = "{\"target\":\"Sample.Tests.csproj\"}";
        var model = new StubLanguageModel(
            respond(toolCall("build_project", target)),
            respond(toolCall("run_tests", target)),
            respond(toolCall("write_file", writeArguments("Calculator.cs", "public static class Calculator { public static int Add(int left, int right) => left + right; }"))),
            respond(toolCall("build_project", target)),
            respond(toolCall("run_tests", target)),
            respond(toolCall("review_code", "{}")),
            respond("Fixed and verified."));
        var runner = createRunner(registry, model, new VerifiedChangesCompletionCriteria(
            root, new SolutionParser(), new ProjectParser(), new MsBuildCompiledSourceEvaluator(commands, approval)), session);

        var actual = await runner.RunAsync(new AgentTask("Fix Calculator.Add so it returns the sum."), timeout.Token);

        actual.Status.Should().Be(AgentStatus.Succeeded);
        session.Build.Should().Be(VerificationState.Passed);
        session.Tests.Should().Be(VerificationState.Passed);
        session.TestCount.Should().Be(1);
        session.ChangedPaths.Should().Contain("Calculator.cs").And.NotContain("CalculatorAcceptanceTests.cs");
        (await File.ReadAllTextAsync(Path.Combine(root, "CalculatorAcceptanceTests.cs"), timeout.Token)).Should().Be(acceptanceTest);
        model.Conversations[2][^1].Content.Should().Contain("Add_Should_ReturnSum");
    }

    [Fact]
    [Trait("Category", "RealDotnet")]
    public async Task RunAsync_Should_RepairBuildError_When_RealDotnetCommandsRun()
    {
        var packagesPath = Environment.GetEnvironmentVariable("NUGET_PACKAGES");
        if (string.IsNullOrWhiteSpace(packagesPath))
        {
            packagesPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".nuget", "packages");
        }

        var nugetConfig = new XDocument(
            new XElement("configuration",
                new XElement("packageSources",
                    new XElement("clear"),
                    new XElement("add", new XAttribute("key", "local-cache"), new XAttribute("value", packagesPath))),
                new XElement("auditSources", new XElement("clear"))));
        await File.WriteAllTextAsync(Path.Combine(root, "NuGet.Config"), nugetConfig.ToString(), TestContext.Current.CancellationToken);

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        timeout.CancelAfter(TimeSpan.FromMinutes(2));
        var pathPolicy = new WorkspacePathPolicy(root);
        var approval = new StubApprovalService(approved: true);
        var session = new CodingSession();
        var commands = new ProcessCommandRunner();
        var registry = new ToolRegistry(
        [
            new ChangeTrackingTool(new WriteFileTool(pathPolicy, approval), session),
            new BuildProjectTool(pathPolicy, commands, approval, root, session, new BuildDiagnosticParser()),
            new RunTestsTool(
                pathPolicy,
                commands,
                approval,
                root,
                session,
                new TestFailureParser(),
                new BuildDiagnosticParser()),
            createReviewTool(session, root)
        ]);
        var model = new StubLanguageModel(
            respond(toolCall("write_file", writeArguments("Sample.Tests.csproj", sampleProject))),
            respond(toolCall("write_file", writeArguments("CalculatorTests.cs", brokenSample))),
            respond(toolCall("build_project", "{}")),
            respond(toolCall("write_file", writeArguments("CalculatorTests.cs", fixedSample))),
            respond(toolCall("build_project", "{}")),
            respond(toolCall("run_tests", "{}")),
            respond(toolCall("review_code", "{}")),
            respond("Fixed and verified."));
        var runner = createRunner(registry, model, new VerifiedChangesCompletionCriteria(
            root, new SolutionParser(), new ProjectParser(), new MsBuildCompiledSourceEvaluator(commands, approval)), session);

        var actual = await runner.RunAsync(new AgentTask("Create a passing test project."), timeout.Token);

        actual.Status.Should().Be(AgentStatus.Succeeded, "the real dotnet workflow must finish within two minutes");
        actual.Summary.Should().Be("Fixed and verified.");
        session.Build.Should().Be(VerificationState.Passed);
        session.Tests.Should().Be(VerificationState.Passed);
        session.TestCount.Should().Be(1);
        model.RequestCount.Should().Be(8);
        var afterFailedBuild = model.Conversations[3][^1].Content;
        afterFailedBuild.Should().Contain("CS1002");
        afterFailedBuild.Should().Contain("CalculatorTests.cs");
    }

    [Fact]
    [Trait("Category", "RealDotnet")]
    public async Task RunAsync_Should_RepairFailedTest_When_RealDotnetCommandsRun()
    {
        var packagesPath = Environment.GetEnvironmentVariable("NUGET_PACKAGES");
        if (string.IsNullOrWhiteSpace(packagesPath))
        {
            packagesPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".nuget", "packages");
        }

        var nugetConfig = new XDocument(
            new XElement("configuration",
                new XElement("packageSources",
                    new XElement("clear"),
                    new XElement("add", new XAttribute("key", "local-cache"), new XAttribute("value", packagesPath))),
                new XElement("auditSources", new XElement("clear"))));
        await File.WriteAllTextAsync(Path.Combine(root, "NuGet.Config"), nugetConfig.ToString(), TestContext.Current.CancellationToken);

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        timeout.CancelAfter(TimeSpan.FromMinutes(2));
        var pathPolicy = new WorkspacePathPolicy(root);
        var approval = new StubApprovalService(approved: true);
        var session = new CodingSession();
        var commands = new ProcessCommandRunner();
        var registry = new ToolRegistry(
        [
            new ChangeTrackingTool(new WriteFileTool(pathPolicy, approval), session),
            new BuildProjectTool(pathPolicy, commands, approval, root, session, new BuildDiagnosticParser()),
            new RunTestsTool(pathPolicy, commands, approval, root, session, new TestFailureParser(), new BuildDiagnosticParser()),
            createReviewTool(session, root)
        ]);
        var model = new StubLanguageModel(
            respond(toolCall("write_file", writeArguments("Sample.Tests.csproj", sampleProject))),
            respond(toolCall("write_file", writeArguments("CalculatorTests.cs", failingTestSample))),
            respond(toolCall("build_project", "{}")),
            respond(toolCall("run_tests", "{}")),
            respond(toolCall("write_file", writeArguments("CalculatorTests.cs", fixedSample))),
            respond(toolCall("build_project", "{}")),
            respond(toolCall("run_tests", "{}")),
            respond(toolCall("review_code", "{}")),
            respond("Fixed and verified."));
        var runner = createRunner(registry, model, new VerifiedChangesCompletionCriteria(
            root, new SolutionParser(), new ProjectParser(), new MsBuildCompiledSourceEvaluator(commands, approval)), session);

        var actual = await runner.RunAsync(new AgentTask("Fix the failing calculator test."), timeout.Token);

        actual.Status.Should().Be(AgentStatus.Succeeded);
        session.Build.Should().Be(VerificationState.Passed);
        session.Tests.Should().Be(VerificationState.Passed);
        session.TestCount.Should().Be(1);
        model.RequestCount.Should().Be(9);
        model.Conversations[4][^1].Content.Should().Contain("Add_Should_ReturnSum");
    }

    public void Dispose()
    {
        if (Directory.Exists(root))
        {
            Directory.Delete(root, recursive: true);
        }

        GC.SuppressFinalize(this);
    }

    private static LanguageModelResponse respond(string content) =>
        new(content, FinishReason.Stop, new TokenUsage(1, 1));

    private static ReviewCodeTool createReviewTool(CodingSession session, string workspaceRoot)
    {
        var git = Substitute.For<IGitAnalyzer>();
        git.AnalyzeAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(GitInfo.NotRepository);
        return new ReviewCodeTool(session, new CodeReviewer(
            git, Substitute.For<IGitDiffAnalyzer>(), Substitute.For<ICodeQualityAnalyzer>(),
            Substitute.For<ICoverageAnalyzer>()), workspaceRoot);
    }

    private static string writeArguments(string path, string content) =>
        JsonSerializer.Serialize(new { path, content });

    private static string toolCall(string name, string argumentsJson) =>
        $"```tool_call\n{{\"name\":\"{name}\",\"arguments\":{argumentsJson}}}\n```";

    private static AgentRunner createRunner(
        IToolRegistry registry,
        ILanguageModel model,
        ICompletionCriteria criteria,
        CodingSession session)
    {
        var executor = new ToolExecutor(registry, new JsonSchemaValidator());

        return new AgentRunner(
            model,
            registry,
            executor,
            new ToolCallParser(),
            new SystemPromptBuilder(),
            new ToolResultFormatter(),
            new NullAgentLogger(),
            new AgentOptions("m"),
            criteria,
            session);
    }
}
