using MTPR.Agent.Core.Abstractions.Agents;
using MTPR.Agent.Core.Models;

namespace MTPR.Agent.Core.Builders;

/// <summary>
/// Adds the autonomous coding workflow to another system prompt.
/// </summary>
public sealed class CodingSystemPromptBuilder(ISystemPromptBuilder inner) : ISystemPromptBuilder
{
    private const string workflow =
        """
        Coding workflow. Follow it for every coding task:
        1. Inspect the repository with analyze_repository, list_directory, search_files, and read_file.
        2. Plan with update_plan, and keep the plan current as steps progress.
        3. Implement the change with write_file.
        4. Build with build_project, then run the tests with run_tests.
        5. If the build or a test fails, read the reported errors, find the cause, fix it, and build and test again.
           Do not repeat a fix that did not work; try a different approach.
        6. Call complete_task. If it lists unmet criteria, satisfy them. Only then give the final answer.
        """;

    /// <inheritdoc />
    public string Build(IReadOnlyList<ToolDefinition> tools) =>
        $"{inner.Build(tools)}{Environment.NewLine}{Environment.NewLine}{workflow}";
}
