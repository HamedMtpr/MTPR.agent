namespace MTPR.Agent.Core.Models.Coding;

/// <summary>
/// Result of the latest build or test run.
/// </summary>
public enum VerificationState
{
    /// <summary>Not run since the last change.</summary>
    NotRun,

    /// <summary>The latest run succeeded.</summary>
    Passed,

    /// <summary>The latest run failed.</summary>
    Failed,
}
