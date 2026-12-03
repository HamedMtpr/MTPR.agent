using System.Text.Json;
using MTPR.Agent.Core.Executors;
using MTPR.Agent.Core.Factories;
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
    [InlineData("run_command")]
    [InlineData("git")]
    public void CreateForCoding_Should_WrapChangingTool(string name)
    {
        var actual = createCodingRegistry();

        actual.Find(name).Should().BeOfType<ChangeTrackingTool>();
    }

    [Fact]
    public void CreateForCoding_Should_NotWrapReadOnlyTool()
    {
        var actual = createCodingRegistry();

        actual.Find("analyze_repository").Should().NotBeOfType<ChangeTrackingTool>();
    }

    private ToolRegistry createCodingRegistry() =>
        AgentToolRegistryFactory.CreateForCoding(
            Root,
            new StubCommandRunner(),
            new CommandAllowListPolicy(["git"]),
            new StubApprovalService(approved: true),
            new CodingSession(),
            new VerifiedChangesCompletionCriteria(Root, new SolutionParser(), new ProjectParser()));

    private ToolRegistry createRegistry(RepositoryAnalysisOptions? options = null) =>
        AgentToolRegistryFactory.Create(
            Root,
            new StubCommandRunner(exitCode: 1),
            new CommandAllowListPolicy(["git"]),
            new StubApprovalService(approved: true),
            options);
}
