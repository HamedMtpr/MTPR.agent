namespace MTPR.Agent.Core.Models.Repositories;

/// <summary>
/// Represents the severity of a code quality issue.
/// </summary>
public enum CodeQualitySeverity
{
    /// <summary>
    /// Informational issue.
    /// </summary>
    Info,

    /// <summary>
    /// Warning that should be addressed.
    /// </summary>
    Warning,

    /// <summary>
    /// Error that must be fixed.
    /// </summary>
    Error
}
