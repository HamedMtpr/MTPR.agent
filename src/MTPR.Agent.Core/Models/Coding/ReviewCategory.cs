namespace MTPR.Agent.Core.Models.Coding;

/// <summary>
/// What aspect of code quality a review issue affects.
/// </summary>
public enum ReviewCategory
{
    /// <summary>
    /// The code does not follow best practices or style guidelines.
    /// </summary>
    CodeQuality,

    /// <summary>
    /// Test coverage is insufficient or tests are missing.
    /// </summary>
    TestCoverage,

    /// <summary>
    /// The change may cause existing functionality to break.
    /// </summary>
    PotentialRegression,

    /// <summary>
    /// The change violates architectural constraints or design patterns.
    /// </summary>
    Architecture
}
