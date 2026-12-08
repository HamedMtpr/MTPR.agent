namespace MTPR.Agent.Core.Models.Engineering;

/// <summary>
/// Kind of engineering work that a task asks for. The kind selects the workflow of the task and the evidence that its completion needs.
/// </summary>
public enum EngineeringTaskKind
{
    /// <summary>A coding task without a workflow or evidence of its own.</summary>
    General,

    /// <summary>A feature that spans several files.</summary>
    Feature,

    /// <summary>A change of the structure of the code that keeps its behavior.</summary>
    Refactoring,

    /// <summary>The investigation and the fix of a bug.</summary>
    BugFix,

    /// <summary>The fix of something that worked before.</summary>
    RegressionFix,

    /// <summary>New tests for existing code.</summary>
    TestGeneration,

    /// <summary>A move of the code to another framework, library or interface.</summary>
    Migration,

    /// <summary>An upgrade of package dependencies.</summary>
    DependencyUpgrade,
}
