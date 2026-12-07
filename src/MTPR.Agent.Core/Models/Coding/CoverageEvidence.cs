namespace MTPR.Agent.Core.Models.Coding;

/// <summary>Coverage reports produced by a single test execution and the changes tested.</summary>
/// <param name="Changes">Workspace changes observed before and after the test run.</param>
/// <param name="Reports">Exact Cobertura report contents from that run.</param>
public sealed record CoverageEvidence(ReviewChangeInput Changes, IReadOnlyList<string> Reports);
