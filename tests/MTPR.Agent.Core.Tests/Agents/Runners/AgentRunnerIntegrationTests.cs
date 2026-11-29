using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Builders;
using MTPR.Agent.Core.Executors;
using MTPR.Agent.Core.Formatters;
using MTPR.Agent.Core.Loggers;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Models.Agents;
using MTPR.Agent.Core.Options;
using MTPR.Agent.Core.Parsers;
using MTPR.Agent.Core.Policies;
using MTPR.Agent.Core.Registries;
using MTPR.Agent.Core.Runners;
using MTPR.Agent.Core.Tests.TestDoubles;
using MTPR.Agent.Core.Tools;
using MTPR.Agent.Core.Validators;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Agents.Runners;

public sealed class AgentRunnerIntegrationTests : IntegrationTest, IDisposable
{
    private const string fileName = "hello.txt";
    private const string fileContent = "Hello from the agent";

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
        var runner = createRunner(registry, model);

        var actual = await runner.RunAsync(new AgentTask("Create hello.txt and verify it."), CancellationToken.None);

        actual.Status.Should().Be(AgentStatus.Succeeded);
        actual.Iterations.Should().Be(3);
        actual.Summary.Should().Be("The file was created and verified.");
        approval.RequestCount.Should().Be(1);
        model.RequestCount.Should().Be(3);
        (await File.ReadAllTextAsync(Path.Combine(root, fileName), TestContext.Current.CancellationToken)).Should().Be(fileContent);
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

    private static string toolCall(string name, string argumentsJson) =>
        $"```tool_call\n{{\"name\":\"{name}\",\"arguments\":{argumentsJson}}}\n```";

    private static AgentRunner createRunner(IToolRegistry registry, ILanguageModel model)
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
            new AgentOptions("m"));
    }
}
