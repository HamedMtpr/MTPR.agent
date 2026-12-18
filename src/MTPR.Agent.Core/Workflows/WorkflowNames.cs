namespace MTPR.Agent.Core.Workflows;

/// <summary>
/// The workflows of the agent: routines that a host chooses by their name and that run without a model. Each one is a definition in the code;
/// what is used again is the method of the work, never a permission, an answer of a model or the result of an earlier run.
/// </summary>
public static class WorkflowNames
{
    /// <summary>
    /// Builds and tests one module. Its input is the name of the module, which names its one test project.
    /// </summary>
    public const string VerifyModule = "dotnet.verify-module";

    /// <summary>
    /// Gets the names of the workflows.
    /// </summary>
    public static IReadOnlyList<string> All { get; } = [VerifyModule];
}
