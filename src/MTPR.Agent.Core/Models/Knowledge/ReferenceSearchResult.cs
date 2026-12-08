namespace MTPR.Agent.Core.Models.Knowledge;

/// <summary>
/// The places where a name occurs in the code of the workspace.
/// </summary>
/// <param name="References">The places in ordinal order of their path and in the order of the lines.</param>
/// <param name="SkippedFiles">The number of C# files that were not searched because of a limit or because they could not be read.</param>
public sealed record ReferenceSearchResult(IReadOnlyList<SymbolReference> References, int SkippedFiles);
