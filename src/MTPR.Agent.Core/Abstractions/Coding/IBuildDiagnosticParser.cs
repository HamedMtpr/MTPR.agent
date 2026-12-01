using MTPR.Agent.Core.Models.Coding;

namespace MTPR.Agent.Core.Abstractions.Coding;

/// <summary>
/// Extracts compiler diagnostics from build output.
/// </summary>
public interface IBuildDiagnosticParser
{
    /// <summary>
    /// Parses build output.
    /// </summary>
    /// <param name="output">The text written by the build.</param>
    /// <returns>The distinct diagnostics in the order they first appear.</returns>
    IReadOnlyList<BuildDiagnostic> Parse(string output);
}
