using System.Text.Json;
using MTPR.Agent.Core.Executors;
using MTPR.Agent.Core.Factories;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Options;
using MTPR.Agent.Core.Policies;
using MTPR.Agent.Core.Registries;
using MTPR.Agent.Core.Tests.TestDoubles;
using MTPR.Agent.Core.Tests.Tools;
using MTPR.Agent.Core.Validators;

namespace MTPR.Agent.Core.Tests.Factories;

public sealed class AgentToolRegistryFactoryTests : WorkspaceTestBase
{
    [Fact]
    public void Create_Should_RegisterAnalyzeRepositoryTool()
    {
        var actual = createRegistry();

        actual.Find("analyze_repository").Should().NotBeNull();
        actual.Definitions.Select(definition => definition.Name).Should().Contain("analyze_repository");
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

    private ToolRegistry createRegistry(RepositoryAnalysisOptions? options = null) =>
        AgentToolRegistryFactory.Create(
            Root,
            new StubCommandRunner(exitCode: 1),
            new CommandAllowListPolicy(["git"]),
            new StubApprovalService(approved: true),
            options);
}
