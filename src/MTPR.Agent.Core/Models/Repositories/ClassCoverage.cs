namespace MTPR.Agent.Core.Models.Repositories;

/// <summary>
/// Represents test coverage for a single class.
/// </summary>
/// <param name="Name">The fully qualified class name.</param>
/// <param name="Filename">The source file path.</param>
/// <param name="LineRate">Line coverage rate for this class.</param>
/// <param name="BranchRate">Branch coverage rate for this class.</param>
public sealed record ClassCoverage(
    string Name,
    string Filename,
    double LineRate,
    double BranchRate);
