namespace MTPR.Agent.Core.Models.Repositories;

/// <summary>
/// Represents test coverage for a single package/assembly.
/// </summary>
/// <param name="Name">The package/assembly name.</param>
/// <param name="LineRate">Line coverage rate for this package.</param>
/// <param name="BranchRate">Branch coverage rate for this package.</param>
/// <param name="Classes">Coverage information per class.</param>
public sealed record PackageCoverage(
    string Name,
    double LineRate,
    double BranchRate,
    IReadOnlyList<ClassCoverage> Classes);
