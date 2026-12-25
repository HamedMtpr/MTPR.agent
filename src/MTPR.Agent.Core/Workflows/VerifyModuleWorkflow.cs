using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Abstractions.Agents;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Models.Agents;
using MTPR.Agent.Core.Models.Coding;
using MTPR.Agent.Core.Parsers;
using MTPR.Agent.Core.Scanners;

namespace MTPR.Agent.Core.Workflows;

/// <summary>
/// Builds and tests one module without a model. Its input is the name of the module, which it maps to the one test project of the module:
/// a test project whose name is the name of the module, or the name of the module followed by <c>.Tests</c>. With none or several it stops.
/// It runs <c>build_project</c> and then <c>run_tests</c> on that project, through the executor of every tool call, so the permissions,
/// the approvals, the limits, the sandbox and the audit log decide as for the agent. Its success means that the build and the tests passed
/// in that project, and nothing more: no change is verified, no task completed and no merge allowed.
/// </summary>
/// <param name="workspaceRoot">The workspace root.</param>
/// <param name="executor">Runs the tool calls of the workflow.</param>
/// <param name="logger">Receives the events of the workflow.</param>
/// <param name="session">Receives the build and the test run.</param>
internal sealed class VerifyModuleWorkflow(string workspaceRoot, IToolExecutor executor, IAgentLogger logger, CodingSession session)
{
    private const string testSuffix = ".Tests";

    private static readonly string[] projectExtensions = [".csproj", ".fsproj", ".vbproj"];
    private static readonly string[] steps = ["build_project", "run_tests"];

    /// <summary>
    /// Builds and tests the module.
    /// </summary>
    /// <param name="module">The name of the module.</param>
    /// <param name="cancellationToken">Stops the workflow.</param>
    /// <returns>The outcome: succeeded when the build and every test of the project passed, and failed otherwise, with the reason.</returns>
    /// <exception cref="OperationCanceledException">The workflow was stopped, also when the step that ran at that time ended normally.</exception>
    public async Task<AgentResult> RunAsync(string module, CancellationToken cancellationToken)
    {
        var projects = await testProjectsOfAsync(module, cancellationToken);

        if (projects.Count != 1)
        {
            return new(
                AgentStatus.Failed,
                projects.Count == 0
                    ? $"No test project belongs to the module '{module}': its name would be the name of the module, or the name of the module followed by '{testSuffix}'. Nothing was built or tested."
                    : $"Several test projects belong to the module '{module}': {string.Join(", ", projects)}. Nothing was built or tested.");
        }

        var target = projects[0];
        var arguments = JsonElement.Parse(new JsonObject { ["target"] = target }.ToJsonString());

        foreach (var (name, position) in steps.Select((name, index) => (name, index + 1)))
        {
            ToolCall call = new(string.Create(CultureInfo.InvariantCulture, $"step-{position}"), name, arguments);

            var described = ToolCallReport.Of(call);

            logger.Log(new(AgentEventKind.ToolStarted, 0, $"{name} ({call.Id})") { Call = described });

            var result = await executor.ExecuteAsync(call, cancellationToken);

            logger.Log(new(AgentEventKind.ToolCompleted, 0, $"{name} ({call.Id}): {result.Status}") { Call = described.EndedWith(result) });

            // A step can end normally although the workflow was stopped while it ran. A workflow that was stopped claims nothing, whatever
            // its step returned, and starts no further step.
            cancellationToken.ThrowIfCancellationRequested();

            if (result.Status != ToolStatus.Succeeded)
            {
                return new(AgentStatus.Failed, $"The module '{module}' did not pass: {name} of '{target}' ended as {result.Status}.{Environment.NewLine}{result.Content}");
            }
        }

        return new(
            AgentStatus.Succeeded,
            string.Create(CultureInfo.InvariantCulture, $"The module '{module}' passed: '{target}' was built and its {session.TestCount} test(s) passed.")
            + " This verifies no change, completes no task and allows no merge.");
    }

    private async Task<List<string>> testProjectsOfAsync(string module, CancellationToken cancellationToken)
    {
        List<string> projects = [];
        var parser = new ProjectParser();

        foreach (var path in new RepositoryScanner().Scan(workspaceRoot).Where(isProject))
        {
            var name = Path.GetFileNameWithoutExtension(path);

            if ((name.Equals(module, StringComparison.OrdinalIgnoreCase) || name.Equals(module + testSuffix, StringComparison.OrdinalIgnoreCase))
                && (await parser.ParseAsync(workspaceRoot, path, cancellationToken)).IsTestProject)
            {
                projects.Add(path);
            }
        }

        return projects;
    }

    private static bool isProject(string path) => projectExtensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase);
}
