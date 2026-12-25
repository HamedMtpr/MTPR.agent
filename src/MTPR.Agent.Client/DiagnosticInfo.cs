namespace MTPR.Agent.Client;

/// <summary>
/// A message of the compiler.
/// </summary>
/// <param name="File">The file that the message is about, or the project when it is about no file.</param>
/// <param name="Line">The line; 0 when the message names none.</param>
/// <param name="Column">The column; 0 when the message names none.</param>
/// <param name="Severity"><c>error</c> or <c>warning</c>.</param>
/// <param name="Code">The code of the message, such as <c>CS1002</c>.</param>
/// <param name="Message">The message.</param>
public sealed record DiagnosticInfo(string File, int Line, int Column, string Severity, string Code, string Message);
