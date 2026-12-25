using System.Text.Json.Serialization;

namespace MTPR.Agent.Client;

/// <summary>
/// How a run ended.
/// </summary>
/// <param name="Status">How the agent ended the run, such as <c>succeeded</c>, <c>failed</c>, <c>cancelled</c> or <c>resourceLimitReached</c>.</param>
/// <param name="Summary">The final answer of the agent, or why the run ended without one.</param>
/// <param name="Iterations">The iterations of the loop of the agent.</param>
/// <param name="Usage">What the run used; <see langword="null"/> when the agent reported nothing.</param>
public sealed record ResultInfo(string Status, string Summary, int Iterations, UsageInfo? Usage)
{
    /// <summary>
    /// Gets the files that the answer to a message changed, relative to the workspace; an empty entry means a change whose location is unknown.
    /// <see langword="null"/> for the run of a task that is no message.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<string>? ChangedFiles { get; init; }
}
