namespace MTPR.Agent.Core.Engineering;

/// <summary>
/// The code of one source file that the tests did not execute.
/// </summary>
/// <param name="Path">The file path relative to the workspace root, using '/' separators.</param>
/// <param name="CoverableLines">The number of lines of the file that can be executed.</param>
/// <param name="UncoveredLines">The number of those lines that no test executed.</param>
/// <param name="UncoveredRanges">The lines that no test executed, as ranges such as '12-18' in the order of the file.</param>
/// <param name="PartlyCoveredLines">The executed lines with a condition of which not every outcome was taken.</param>
internal sealed record CoverageGap(
    string Path,
    int CoverableLines,
    int UncoveredLines,
    IReadOnlyList<string> UncoveredRanges,
    IReadOnlyList<int> PartlyCoveredLines);
