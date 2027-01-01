using System.Text.Json;
using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Abstractions.Agents;
using MTPR.Agent.Core.Abstractions.Extensions;
using MTPR.Agent.Core.Abstractions.Knowledge;
using MTPR.Agent.Core.Executors;
using MTPR.Agent.Core.Factories;
using MTPR.Agent.Core.Knowledge;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Models.Coding;
using MTPR.Agent.Core.Options;
using MTPR.Agent.Core.Parsers;
using MTPR.Agent.Core.Policies;
using MTPR.Agent.Core.Registries;
using MTPR.Agent.Core.Tests.TestDoubles;
using MTPR.Agent.Core.Tests.Tools;
using MTPR.Agent.Core.Tools;
using MTPR.Agent.Core.Validators;

namespace MTPR.Agent.Core.Tests.Factories;

public sealed class AgentToolRegistryFactoryTests : WorkspaceTestBase
{
    [Fact]
    public async Task ExecuteAsync_Should_ReportGitFailure_When_GeneratingCommitMessage()
    {
        var executor = new ToolExecutor(createRegistry(), new JsonSchemaValidator());
        var call = new ToolCall("call-1", "generate_commit_message", JsonSerializer.Deserialize<JsonElement>("{}"));

        var result = await executor.ExecuteAsync(call, TestContext.Current.CancellationToken);

        result.Status.Should().Be(ToolStatus.Failed);
        result.Content.Should().Contain("Cannot inspect staged changes");
    }

    [Fact]
    public void Create_Should_RegisterAnalyzeRepositoryTool()
    {
        var actual = createRegistry();

        actual.Find("analyze_repository").Should().NotBeNull();
        actual.Definitions.Select(definition => definition.Name).Should().Contain("analyze_repository");
    }

    [Fact]
    public void Create_Should_RegisterGenerateCommitMessageTool()
    {
        var actual = createRegistry();

        actual.Find("generate_commit_message").Should().NotBeNull();
        actual.Definitions.Select(definition => definition.Name).Should().Contain("generate_commit_message");
    }

    [Fact]
    public async Task ExecuteAsync_Should_DescribeRepository_When_AgentCallsAnalyzeRepository()
    {
        File.WriteAllText(PathOf("Sample.sln"), "");
        File.WriteAllText(PathOf("Sample.csproj"), "<Project Sdk=\"Microsoft.NET.Sdk\" />");
        File.WriteAllText(PathOf("Sample.cs"), "public sealed class Greeter { }");
        var executor = new ToolExecutor(createRegistry(), new JsonSchemaValidator());
        var call = new ToolCall("call-1", "analyze_repository", JsonSerializer.Deserialize<JsonElement>("{}"));

        var actual = await executor.ExecuteAsync(call, TestContext.Current.CancellationToken);

        actual.Status.Should().Be(ToolStatus.Succeeded);
        actual.Content.Should().Contain("Sample.csproj").And.Contain("Sample.sln").And.Contain("Greeter");
    }

    [Fact]
    public void Create_Should_RegisterAnalyzeRepositoryTool_When_OptionsAreProvided()
    {
        var actual = createRegistry(new RepositoryAnalysisOptions(maxSourceFiles: 1));

        actual.Find("analyze_repository").Should().NotBeNull();
    }

    [Fact]
    public void CreateForCoding_Should_RegisterCodingTools()
    {
        var actual = createCodingRegistry();

        actual.Definitions.Select(definition => definition.Name)
            .Should()
            .Contain(["update_plan", "build_project", "run_tests", "complete_task", "write_file"]);
    }

    [Fact]
    public void CreateForCoding_Should_RegisterReviewTool_When_OptionsAreProvided()
    {
        var registry = AgentToolRegistryFactory.CreateForCoding(
            Root, new StubCommandRunner(), new CommandAllowListPolicy(["git"]),
            new StubApprovalService(true), new CodingSession(),
            new VerifiedChangesCompletionCriteria(Root, new SolutionParser(), new ProjectParser()),
            new RepositoryAnalysisOptions(maxSourceFiles: 1));

        registry.Find("review_code").Should().NotBeNull();
    }

    [Theory]
    [InlineData("write_file")]
    [InlineData("edit_file")]
    [InlineData("move_file")]
    [InlineData("delete_file")]
    [InlineData("run_command")]
    [InlineData("git")]
    [InlineData("update_package")]
    public void CreateForCoding_Should_WrapChangingTool(string name)
    {
        var actual = createCodingRegistry();

        actual.Find(name).Should().BeOfType<ChangeTrackingTool>();
    }

    [Theory]
    [InlineData("analyze_repository")]
    [InlineData("record_progress")]
    [InlineData("find_untested_code")]
    [InlineData("list_packages")]
    [InlineData("prepare_pull_request")]
    public void CreateForCoding_Should_NotWrapReadOnlyTool(string name)
    {
        var actual = createCodingRegistry();

        actual.Find(name).Should().NotBeNull().And.NotBeOfType<ChangeTrackingTool>();
    }

    [Fact]
    public void Create_Should_RegisterTheToolsThatChangeFiles_InTheirOrder()
    {
        var names = createRegistry().Definitions.Select(definition => definition.Name).ToList();

        names.SkipWhile(name => name != "write_file").Take(4).Should().Equal("write_file", "edit_file", "move_file", "delete_file");
    }

    [Fact]
    public void CreateForCoding_Should_AddTheEngineeringTools_AfterTheCodingTools()
    {
        var names = createCodingRegistry().Definitions.Select(definition => definition.Name);

        names.Should().EndWith(
        [
            "update_plan",
            "build_project",
            "run_tests",
            "review_code",
            "complete_task",
            "record_progress",
            "find_untested_code",
            "list_packages",
            "update_package",
            "prepare_pull_request"
        ]);
    }

    [Fact]
    public void CreateForCoding_Should_OfferTheVerificationOfAChange_BesideTheSingleTools_OnlyWhenItIsSwitchedOn()
    {
        var session = new CodingSession();
        var registry = AgentToolRegistryFactory.CreateForCoding(
            Root,
            new StubCommandRunner(),
            new CommandAllowListPolicy(["git"]),
            new StubApprovalService(approved: true),
            session,
            new VerifiedChangesCompletionCriteria(Root, new SolutionParser(), new ProjectParser()),
            analysisOptions: null,
            substantiveReviewer: null,
            extensions: null,
            knowledge: null,
            canRead: null,
            verifyChange: true);
        var names = registry.Definitions.Select(definition => definition.Name).ToList();

        // The single tools stay, for a bug that is reproduced and for the tests before the first change.
        names.SkipWhile(name => name != "build_project").Take(5).Should().Equal("build_project", "run_tests", "review_code", "verify_change", "complete_task");
        registry.Find("verify_change").Should().BeOfType<VerifyChangeTool>();
        createCodingRegistry().Find("verify_change").Should().BeNull("the tool is switched off by default");
    }

    [Theory]
    [InlineData("""{"target":"src"}""", 0, "The target 'src' must be a solution or project file")]
    [InlineData("{}", 1, "MSB1011")]
    public async Task VerifyChange_Should_NotVerifyATargetThatTheBuildCannotTell(string arguments, int commands, string reason)
    {
        // A directory is no target, and a workspace with several solutions has none without one: the build refuses both, and nothing is verified.
        var session = new CodingSession();
        var runner = new StubCommandRunner(
            exitCode: 1,
            output: "MSBUILD : error MSB1011: Specify which project or solution file to use because this folder contains more than one project or solution file.");
        var registry = AgentToolRegistryFactory.CreateForCoding(
            Root,
            runner,
            new CommandAllowListPolicy(["git"]),
            new StubApprovalService(approved: true),
            session,
            new VerifiedChangesCompletionCriteria(Root, new SolutionParser(), new ProjectParser()),
            analysisOptions: null,
            substantiveReviewer: null,
            extensions: null,
            knowledge: null,
            canRead: null,
            verifyChange: true);
        var executor = new ToolExecutor(registry, new JsonSchemaValidator());
        var call = new ToolCall("call-1", "verify_change", JsonElement.Parse(arguments)) { Steps = new ExecutorSteps(executor) };

        var actual = await executor.ExecuteAsync(call, TestContext.Current.CancellationToken);

        actual.Status.Should().Be(ToolStatus.Failed);
        actual.Content.Should().StartWith("Not verified: build_project did not succeed.").And.Contain(reason);
        actual.Content.Should().NotContain("run_tests (call-1.2)", "nothing runs after the build that failed");
        runner.RunCount.Should().Be(commands);
        session.Build.Should().NotBe(VerificationState.Passed);
    }

    [Fact]
    public async Task CreateForCoding_Should_RecordBothPaths_When_AFileIsMoved()
    {
        var session = new CodingSession();
        var registry = createCodingRegistry(session, extensions: null);
        File.WriteAllText(PathOf("Order.cs"), "class Order { }");
        session.RecordBuild(true);

        var actual = await registry.Find("move_file")!.ExecuteAsync(
            CreateCall("move_file", """{ "source": "Order.cs", "destination": "src/PurchaseOrder.cs" }"""),
            TestContext.Current.CancellationToken);

        actual.Status.Should().Be(ToolStatus.Succeeded, actual.Content);
        session.ChangedPaths.Should().BeEquivalentTo("Order.cs", "src/PurchaseOrder.cs");
        session.Build.Should().Be(VerificationState.NotRun);
    }

    [Fact]
    public async Task CreateForCoding_Should_RecordTheChangedFilesAndTheUpgrade_When_APackageIsUpdated()
    {
        var session = new CodingSession();
        var registry = createCodingRegistry(session, extensions: null);
        Directory.CreateDirectory(PathOf(Path.Combine("src", "App")));
        File.WriteAllText(
            PathOf(Path.Combine("src", "App", "App.csproj")),
            """<Project Sdk="Microsoft.NET.Sdk"><ItemGroup><PackageReference Include="Serilog" Version="3.1.1" /></ItemGroup></Project>""");
        session.RecordBuild(true);

        // The path of the call limits where the version changes; it does not name the changed file.
        var actual = await registry.Find("update_package")!.ExecuteAsync(
            CreateCall("update_package", """{ "name": "Serilog", "version": "4.0.0", "path": "src" }"""),
            TestContext.Current.CancellationToken);

        actual.Status.Should().Be(ToolStatus.Succeeded, actual.Content);
        session.ChangedPaths.Should().Equal("src/App/App.csproj");
        session.PackageUpgrades.Should().Equal(new PackageUpgrade("Serilog", "3.1.1", "4.0.0"));
        session.Build.Should().Be(VerificationState.NotRun);
    }

    [Theory]
    [InlineData("move_file", """{ "source": "Missing.cs", "destination": "Order.cs" }""", true)]
    [InlineData("move_file", """{ "source": "App.csproj", "destination": "App.csproj" }""", true)]
    [InlineData("update_package", """{ "name": "Serilog", "version": "3.1.1" }""", true)]
    [InlineData("run_command", """{ "command": "git gc" }""", false)]
    [InlineData("git", """{ "operation": "add", "paths": ["App.csproj"] }""", false)]
    public async Task CreateForCoding_Should_KeepVerification_When_NoFileChanged_AndTheToolCanChangeNothingElse(string name, string arguments, bool isKept)
    {
        var session = new CodingSession();
        var registry = createCodingRegistry(session, extensions: null);
        File.WriteAllText(
            PathOf("App.csproj"),
            """<Project Sdk="Microsoft.NET.Sdk"><ItemGroup><PackageReference Include="Serilog" Version="3.1.1" /></ItemGroup></Project>""");
        session.RecordBuild(true);

        var actual = await registry.Find(name)!.ExecuteAsync(CreateCall(name, arguments), TestContext.Current.CancellationToken);

        actual.Status.Should().Be(isKept ? ToolStatus.Failed : ToolStatus.Succeeded, actual.Content);
        session.ChangedPaths.Should().BeEmpty();
        session.Build.Should().Be(isKept ? VerificationState.Passed : VerificationState.NotRun);
    }

    [Fact]
    public async Task CreateForCoding_Should_KeepVerification_When_ProgressIsRecorded()
    {
        var session = new CodingSession();
        var registry = createCodingRegistry(session, extensions: null);
        session.RecordBuild(true);

        await registry.Find("record_progress")!.ExecuteAsync(
            CreateCall("record_progress", """{ "notes": "The cause is known." }"""),
            TestContext.Current.CancellationToken);

        session.ProgressNotes.Should().Be("The cause is known.");
        session.Build.Should().Be(VerificationState.Passed);
    }

    [Fact]
    public void Create_Should_AddToolsOfExtensions_AfterBuiltInTools()
    {
        var tool = new StubTool("sample__greet");

        var actual = createRegistry(extensions: new StubExtensionCatalog([tool]));

        actual.Find("sample__greet").Should().BeSameAs(tool);
        actual.Definitions.Select(definition => definition.Name).Should().Contain("read_file").And.EndWith("sample__greet");
    }

    [Fact]
    public void CreateForCoding_Should_AddToolsOfExtensions_AfterCodingTools()
    {
        var read = new StubTool("sample__read");
        var write = new StubTool("sample__write");

        var actual = createCodingRegistry(new CodingSession(), new StubExtensionCatalog([read, write], ["sample__write"]));

        actual.Definitions.Select(definition => definition.Name).Should().Contain("complete_task").And.EndWith(["sample__read", "sample__write"]);

        // Only the tool that can change workspace files is wrapped; a read-only tool keeps the verification results.
        actual.Find("sample__read").Should().BeSameAs(read);
        actual.Find("sample__write").Should().BeOfType<ChangeTrackingTool>();
    }

    [Fact]
    public async Task CreateForCoding_Should_DiscardVerification_When_ExtensionToolChangesWorkspace()
    {
        var session = new CodingSession();
        var read = new StubTool("sample__read");
        var write = new WorkspaceChangingStubTool(
            "sample__write",
            () => File.WriteAllText(PathOf("Generated.cs"), "public sealed class Generated;"));
        var registry = createCodingRegistry(session, new StubExtensionCatalog([read, write], ["sample__write"]));

        session.RecordBuild(true);
        await registry.Find("sample__read")!.ExecuteAsync(CreateCall("sample__read", "{}"), TestContext.Current.CancellationToken);
        session.Build.Should().Be(VerificationState.Passed);

        // The path argument of an extension tool does not name the change. The change is found in the workspace.
        await registry.Find("sample__write")!.ExecuteAsync(
            CreateCall("sample__write", """{ "path": "template.txt" }"""),
            TestContext.Current.CancellationToken);

        session.Build.Should().Be(VerificationState.NotRun);
        session.ChangedPaths.Should().Equal("Generated.cs");
    }

    [Fact]
    public void Create_Should_AddToolsOfKnowledge_AfterBuiltInTools_AndBeforeToolsOfExtensions()
    {
        var search = new StubTool("find_symbols");
        var greet = new StubTool("sample__greet");

        var actual = createRegistry(extensions: new StubExtensionCatalog([greet]), knowledge: knowledgeWith(search));

        actual.Find("find_symbols").Should().BeSameAs(search);
        actual.Definitions.Select(definition => definition.Name).Should().Contain("read_file").And.EndWith(["find_symbols", "sample__greet"]);
    }

    [Fact]
    public void Create_Should_AddToolsOfKnowledge_When_NoExtensionsAreGiven()
    {
        var actual = createRegistry(knowledge: knowledgeWith(new StubTool("find_symbols"), new StubTool("recall")));

        actual.Definitions.Select(definition => definition.Name).Should().Contain("read_file").And.EndWith(["find_symbols", "recall"]);
    }

    [Fact]
    public void CreateForCoding_Should_AddToolsOfKnowledge_AfterCodingTools_AndBeforeToolsOfExtensions()
    {
        var search = new StubTool("find_symbols");
        var write = new StubTool("sample__write");

        var actual = createCodingRegistry(new CodingSession(), new StubExtensionCatalog([write], ["sample__write"]), knowledgeWith(search));

        actual.Definitions.Select(definition => definition.Name).Should().Contain("complete_task").And.EndWith(["find_symbols", "sample__write"]);
    }

    [Fact]
    public async Task CreateForCoding_Should_KeepVerification_When_KnowledgeToolIsCalled()
    {
        var session = new CodingSession();
        var search = new StubTool("find_symbols");
        var registry = createCodingRegistry(session, extensions: null, knowledgeWith(search));

        session.RecordBuild(true);
        await registry.Find("find_symbols")!.ExecuteAsync(CreateCall("find_symbols", "{}"), TestContext.Current.CancellationToken);

        // A knowledge tool only reads, so it is not wrapped and the build result stays valid.
        registry.Find("find_symbols").Should().BeSameAs(search);
        search.ExecutionCount.Should().Be(1);
        session.Build.Should().Be(VerificationState.Passed);
    }

    [Fact]
    public async Task CreateForCoding_Should_KeepWhatASearchOfTheDocumentationReturned_ForTheReviewerOfTheTask()
    {
        var session = new CodingSession();
        var documentation = new StubTool("search_documentation");
        var symbols = new StubTool("find_symbols");
        var registry = createCodingRegistry(session, extensions: null, knowledgeWith(symbols, documentation));

        session.RecordBuild(true);
        await registry.Find("find_symbols")!.ExecuteAsync(CreateCall("find_symbols", "{}"), TestContext.Current.CancellationToken);
        await registry.Find("search_documentation")!.ExecuteAsync(CreateCall("search_documentation", """{"query":"rules"}"""), TestContext.Current.CancellationToken);

        // The reviewer of a task does not see its conversation. What the documentation said reaches it through the session.
        registry.Find("search_documentation").Should().BeOfType<LookupTrackingTool>();
        registry.Definitions.Select(definition => definition.Name).Should().EndWith(["find_symbols", "search_documentation"]);
        documentation.ExecutionCount.Should().Be(1);
        session.Lookups.Should().Equal(new DocumentationLookup("search_documentation", """{"query":"rules"}""", "search_documentation"));
        session.Build.Should().Be(VerificationState.Passed);
    }

    [Fact]
    public void BuiltInTools_Should_NotUseNamespaceSeparatorOfExtensionTools()
    {
        var names = createRegistry().Definitions.Concat(createCodingRegistry().Definitions).Select(definition => definition.Name);

        // An extension tool is named '<extension>__<tool>', so it can never take the name of a built-in tool.
        names.Should().NotContain(name => name.Contains(ExtensionNameValidator.ToolNamespaceSeparator));
    }

    private static WorkspaceKnowledge knowledgeWith(params ITool[] tools) =>
        new(tools, Substitute.For<IContextBuilder>(), runJournal: null);

    private ToolRegistry createCodingRegistry() => createCodingRegistry(new CodingSession(), extensions: null);

    private ToolRegistry createCodingRegistry(CodingSession session, IExtensionCatalog? extensions, IWorkspaceKnowledge? knowledge = null) =>
        AgentToolRegistryFactory.CreateForCoding(
            Root,
            new StubCommandRunner(),
            new CommandAllowListPolicy(["git"]),
            new StubApprovalService(approved: true),
            session,
            new VerifiedChangesCompletionCriteria(Root, new SolutionParser(), new ProjectParser()),
            extensions: extensions,
            knowledge: knowledge);

    private ToolRegistry createRegistry(
        RepositoryAnalysisOptions? options = null,
        IExtensionCatalog? extensions = null,
        IWorkspaceKnowledge? knowledge = null) =>
        AgentToolRegistryFactory.Create(
            Root,
            new StubCommandRunner(exitCode: 1),
            new CommandAllowListPolicy(["git"]),
            new StubApprovalService(approved: true),
            options,
            extensions,
            knowledge);

    /// <summary>
    /// Runs the steps of a composite call through an executor, as the runner of the agent does.
    /// </summary>
    private sealed class ExecutorSteps(IToolExecutor executor) : IToolCallDispatcher
    {
        public Task<ToolResult> DispatchAsync(ToolCall call, CancellationToken cancellationToken) => executor.ExecuteAsync(call, cancellationToken);
    }
}
