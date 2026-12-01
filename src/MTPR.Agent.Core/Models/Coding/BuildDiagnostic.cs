namespace MTPR.Agent.Core.Models.Coding;

/// <summary>
/// A compiler or MSBuild message found in build output.
/// </summary>
/// <param name="File">The file the message refers to.</param>
/// <param name="Line">The line number, or <c>0</c> when the message has no location.</param>
/// <param name="Column">The column number, or <c>0</c> when the message has no location.</param>
/// <param name="Severity">Either <c>error</c> or <c>warning</c>.</param>
/// <param name="Code">The diagnostic code, such as <c>CS1002</c>.</param>
/// <param name="Message">The diagnostic text.</param>
public sealed record BuildDiagnostic(
    string File,
    int Line,
    int Column,
    string Severity,
    string Code,
    string Message)
{
    /// <summary>
    /// Gets a value that tells whether the diagnostic is an error.
    /// </summary>
    public bool IsError => Severity == "error";

    /// <inheritdoc />
    public override string ToString() =>
        Line > 0
            ? $"{File}({Line},{Column}): {Severity} {Code}: {Message}"
            : $"{File}: {Severity} {Code}: {Message}";
}
