using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Factories;
using MTPR.Agent.Core.Loggers;
using MTPR.Agent.Core.Models.Security;
using MTPR.Agent.Core.Options;
using MTPR.Agent.Core.Policies;
using MTPR.Agent.Core.Runners;

namespace MTPR.Agent.ProviderSimulator.Tests;

/// <summary>
/// Base of the tests that run the agent against the simulator. The agent is assembled as a host assembles it, with the production options
/// of M12, and only reads its workspace, so a run needs no compiler and no Git.
/// </summary>
public abstract class AgentSimulatorTest : SimulatorTest
{
    protected const string Task = "Explain what the greeter does.";
    protected const string ListFiles = "```tool_call\n{\"name\":\"list_directory\",\"arguments\":{\"path\":\".\"}}\n```";
    protected const string ReadNotes = "```tool_call\n{\"name\":\"read_file\",\"arguments\":{\"path\":\"docs/notes.md\"}}\n```";
    protected const string Complete = "```tool_call\n{\"name\":\"complete_task\",\"arguments\":{}}\n```";
    protected const string FinalAnswer = "The greeter greets by name.";

    /// <summary>
    /// Gets the retries of a failed model call in these tests: three attempts with short waits, and a provider is given at most two seconds.
    /// </summary>
    protected static RetryOptions Retry { get; } = new(maxAttempts: 3, initialDelay: TimeSpan.FromMilliseconds(10), maxDelay: TimeSpan.FromSeconds(2));

    protected string Workspace => PathOf("workspace");

    protected async Task CreateWorkspaceAsync()
    {
        Directory.CreateDirectory(Path.Combine(Workspace, "docs"));
        await File.WriteAllTextAsync(Path.Combine(Workspace, "README.md"), "# Sample\n", Token);
        await File.WriteAllTextAsync(Path.Combine(Workspace, "docs", "notes.md"), "# Notes\n\nThe greeter greets by name.\n", Token);
    }

    /// <returns>A runner whose model is a provider of the agent that calls the simulator, in the given form of the tool calls.</returns>
    protected AgentRunner CreateRunner(ILanguageModel model, ToolCallForm toolCalls = ToolCallForm.Text) =>
        AgentRunnerFactory.CreateForCoding(
            model,
            Workspace,
            new ProcessCommandRunner(),
            new CommandAllowListPolicy([]),
            new RefusingApprovalService(),
            NullAgentLogger.Instance,
            new AgentOptions("simulated-model", maxIterations: 8, toolCalls: toolCalls),
            production: new ProductionOptions(permissions: new PermissionOptions(PermissionMode.ReadOnly), retry: Retry));

    private sealed class RefusingApprovalService : IApprovalService
    {
        public Task<bool> RequestApprovalAsync(string action, string details, CancellationToken cancellationToken) => System.Threading.Tasks.Task.FromResult(false);
    }
}
