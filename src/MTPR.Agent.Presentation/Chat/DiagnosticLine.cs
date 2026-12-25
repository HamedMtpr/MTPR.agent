using System.Globalization;
using MTPR.Agent.Client;

namespace MTPR.Agent.Presentation.Chat;

/// <summary>
/// A message of the compiler.
/// </summary>
/// <param name="Place">The file, and the line and the column in it when they are known.</param>
/// <param name="Code">The code of the message, such as <c>CS0103</c>.</param>
/// <param name="Message">What the compiler says.</param>
/// <param name="IsError">Whether the build failed because of it; otherwise it is a warning.</param>
public sealed record DiagnosticLine(string Place, string Code, string Message, bool IsError)
{
    /// <summary>
    /// Describes a message of the compiler.
    /// </summary>
    /// <param name="diagnostic">The message, as the service reported it.</param>
    /// <returns>The line.</returns>
    internal static DiagnosticLine Of(DiagnosticInfo diagnostic) =>
        new(
            diagnostic.Line > 0 ? string.Create(CultureInfo.InvariantCulture, $"{diagnostic.File}({diagnostic.Line},{diagnostic.Column})") : diagnostic.File,
            diagnostic.Code,
            diagnostic.Message,
            diagnostic.Severity == "error");
}
