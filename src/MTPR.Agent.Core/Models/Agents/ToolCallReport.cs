using System.Text.Json;
using MTPR.Agent.Core.Models.Coding;
using MTPR.Agent.Core.Models.Repositories;

namespace MTPR.Agent.Core.Models.Agents;

/// <summary>
/// A tool call as the execution log describes it: what was asked for and, once the call has ended, what came of it.
/// The monitor of a run removes the secrets from it and shortens what is too long to be kept for every call.
/// </summary>
/// <param name="Id">Identifier of the call. It is unique within a run, and the calls of another run have the same identifiers.</param>
/// <param name="Tool">Name of the tool.</param>
/// <param name="Arguments">JSON arguments of the call.</param>
public sealed record ToolCallReport(string Id, string Tool, JsonElement Arguments)
{
    /// <summary>
    /// Gets the identifier of the composite call that runs this call as one of its steps; <see langword="null"/> for any other call.
    /// </summary>
    public string? ParentId { get; init; }

    /// <summary>
    /// Gets the outcome of the call; <see langword="null"/> while the call runs.
    /// </summary>
    public ToolStatus? Status { get; init; }

    /// <summary>
    /// Gets what the language model is told about the outcome; <see langword="null"/> while the call runs.
    /// </summary>
    public string? Result { get; init; }

    /// <summary>
    /// Gets the changes that the call made to the files of the workspace, as far as they are known.
    /// </summary>
    public IReadOnlyList<FileChange> Changes { get; init; } = [];

    /// <summary>
    /// Gets the number of changes that <see cref="Changes"/> leaves out, because the call changed too many files to list them.
    /// </summary>
    public int FurtherChanges { get; init; }

    /// <summary>
    /// Gets the messages of the compiler, the errors before the warnings. A long list is cut.
    /// </summary>
    public IReadOnlyList<BuildDiagnostic> Diagnostics { get; init; } = [];

    /// <summary>
    /// Gets what the tests of the call came to; <see langword="null"/> when it ran none.
    /// </summary>
    public TestSummary? Tests { get; init; }

    /// <summary>
    /// Describes a call that is about to run.
    /// </summary>
    internal static ToolCallReport Of(ToolCall call) => new(call.Id, call.Name, call.Arguments) { ParentId = call.ParentId };

    /// <summary>
    /// Describes the call after it ended.
    /// </summary>
    internal ToolCallReport EndedWith(ToolResult result) => this with
    {
        Status = result.Status,
        Result = result.Content,
        Changes = result.Changes,
        Diagnostics = result.Diagnostics,
        Tests = result.Tests
    };
}
