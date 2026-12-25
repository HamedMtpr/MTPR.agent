using MTPR.Agent.Core.Models.Coding;
using MTPR.Agent.Core.Models.Repositories;

namespace MTPR.Agent.Core.Models;

/// <summary>
/// Outcome of a tool invocation. The language model receives the status and the content; the other parts are for whoever shows the run.
/// </summary>
/// <param name="CallId">Identifier of the <see cref="ToolCall"/> this result answers.</param>
/// <param name="Status">Outcome of the invocation.</param>
/// <param name="Content">Output on success, or an error message otherwise.</param>
public sealed record ToolResult(
    string CallId,
    ToolStatus Status,
    string Content)
{
    /// <summary>
    /// Gets the changes that the invocation made to the files of the workspace, as far as they are known.
    /// </summary>
    public IReadOnlyList<FileChange> Changes { get; init; } = [];

    /// <summary>
    /// Gets the messages of the compiler in the output, the errors before the warnings. A long list is cut.
    /// </summary>
    public IReadOnlyList<BuildDiagnostic> Diagnostics { get; init; } = [];

    /// <summary>
    /// Gets what the tests of the invocation came to; <see langword="null"/> when it ran none.
    /// </summary>
    public TestSummary? Tests { get; init; }
}
