using System.Text.Json;
using System.Text.Json.Serialization;

namespace MTPR.Agent.Client;

/// <summary>
/// A call of a tool: what the agent asked for and, once the call has ended, what came of it. Secrets are removed, and what is too long is cut.
/// </summary>
/// <param name="Id">The identifier of the call. It is unique in its run, and the calls of another run have the same identifiers.</param>
/// <param name="Tool">The name of the tool, such as <c>edit_file</c>.</param>
/// <param name="Arguments">The arguments of the call.</param>
public sealed record ToolCallInfo(string Id, string Tool, JsonElement Arguments)
{
    /// <summary>
    /// Gets the call that runs this one as one of its steps, such as the call of <c>verify_change</c>; <see langword="null"/> for any other call.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Parent { get; init; }

    /// <summary>
    /// Gets how the call ended: <c>succeeded</c>, <c>failed</c> or <c>denied</c>; <see langword="null"/> while it runs.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Status { get; init; }

    /// <summary>
    /// Gets what the model is told about the outcome; <see langword="null"/> while the call runs.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Result { get; init; }

    /// <summary>
    /// Gets the changes that the call made to the files of the workspace, as far as they are known.
    /// </summary>
    public IReadOnlyList<ChangeInfo> Changes { get; init; } = [];

    /// <summary>
    /// Gets the number of changes that <see cref="Changes"/> leaves out, because the call changed too many files to list them.
    /// </summary>
    public int FurtherChanges { get; init; }

    /// <summary>
    /// Gets the messages of the compiler, the errors before the warnings. A long list is cut.
    /// </summary>
    public IReadOnlyList<DiagnosticInfo> Diagnostics { get; init; } = [];

    /// <summary>
    /// Gets what the tests of the call came to; <see langword="null"/> when it ran none.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public TestsInfo? Tests { get; init; }
}
