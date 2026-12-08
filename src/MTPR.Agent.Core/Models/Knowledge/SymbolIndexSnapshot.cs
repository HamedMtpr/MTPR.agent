namespace MTPR.Agent.Core.Models.Knowledge;

/// <summary>
/// The symbol index of a workspace at the time of a query.
/// </summary>
/// <param name="Files">The indexed C# files in ordinal order of their path.</param>
/// <param name="SkippedFiles">The number of C# files that were not indexed because of a limit or because they could not be read.</param>
public sealed record SymbolIndexSnapshot(IReadOnlyList<SourceFileSymbols> Files, int SkippedFiles);
