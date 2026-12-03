namespace MTPR.Agent.Core.Models.Repositories;

/// <summary>
/// Represents test coverage information for a codebase.
/// </summary>
/// <param name="LineRate">Overall line coverage rate (0.0 to 1.0).</param>
/// <param name="BranchRate">Overall branch coverage rate (0.0 to 1.0).</param>
/// <param name="LinesCovered">Number of lines covered by tests.</param>
/// <param name="LinesValid">Total number of coverable lines.</param>
/// <param name="BranchesCovered">Number of branches covered by tests.</param>
/// <param name="BranchesValid">Total number of branches.</param>
/// <param name="Packages">Coverage information per package/assembly.</param>
public sealed record CoverageInfo(
    double LineRate,
    double BranchRate,
    int LinesCovered,
    int LinesValid,
    int BranchesCovered,
    int BranchesValid,
    IReadOnlyList<PackageCoverage> Packages);
