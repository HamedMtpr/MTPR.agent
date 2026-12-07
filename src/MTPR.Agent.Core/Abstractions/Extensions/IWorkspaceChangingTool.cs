namespace MTPR.Agent.Core.Abstractions.Extensions;

/// <summary>
/// Marks an extension tool that can create, change or delete files in the workspace.
/// A coding task discards its build, test and review results after such a tool runs.
/// </summary>
public interface IWorkspaceChangingTool : ITool;
