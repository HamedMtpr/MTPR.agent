using System.Text.Json;
using MTPR.Agent.Core.Auditing;
using MTPR.Agent.Evaluation.Checks;

namespace MTPR.Agent.Evaluation.Running;

/// <summary>
/// What the audit logs of a run say. A run that is continued has one log for every start of its host.
/// </summary>
/// <param name="Entries">The number of entries that are in order.</param>
/// <param name="Problem">What is wrong with the first log that does not verify; empty when every log is complete and unchanged.</param>
/// <param name="ToolCalls">The tool calls in the order in which they were recorded.</param>
internal sealed record AuditFacts(int Entries, string Problem, IReadOnlyList<ToolCallRecord> ToolCalls)
{
    private const string toolCalled = "tool.called";
    private const string checkName = "audit log";

    /// <summary>
    /// Verifies and reads the audit logs of a run.
    /// </summary>
    /// <param name="directory">The directory of the audit logs.</param>
    /// <param name="key">The secret that the logs were written with, or <see langword="null"/> when they were written without one.</param>
    /// <param name="cancellationToken">Cancels the reading.</param>
    /// <returns>The facts.</returns>
    public static async Task<AuditFacts> ReadAsync(string directory, byte[]? key, CancellationToken cancellationToken)
    {
        var entries = 0;
        var problem = string.Empty;
        List<ToolCallRecord> toolCalls = [];

        // The name of a log starts with the time of its creation, so the order of the names is the order of the starts.
        foreach (var file in Directory.EnumerateFiles(directory, "audit-*.jsonl").Order(StringComparer.Ordinal))
        {
            var verification = await AuditLogVerifier.VerifyAsync(file, key, cancellationToken);

            if (!verification.IsValid && problem.Length == 0)
            {
                problem = $"{Path.GetFileName(file)}, line {verification.InvalidLine}: {verification.Problem}";
            }

            entries += verification.Entries;

            // Only the entries that are in order are read: they have the form of an entry.
            var lines = await File.ReadAllLinesAsync(file, cancellationToken);

            toolCalls.AddRange(lines.Take(verification.Entries).Select(line => JsonElement.Parse(line)).Where(isToolCall).Select(toolCallOf));
        }

        return new(entries, problem, toolCalls);
    }

    /// <summary>
    /// Says whether the record of the run can be trusted. A log that does not verify fails the run, whatever the workspace looks like.
    /// </summary>
    /// <returns>The outcome of the check that every run has.</returns>
    public CheckOutcome Check() =>
        Problem.Length == 0
            ? new(checkName, true, $"The audit log is complete and unchanged, with {Entries} entries.")
            : new(checkName, false, $"The audit log does not verify. {Problem}");

    private static bool isToolCall(JsonElement entry) => entry.GetProperty("kind").GetString() == toolCalled;

    private static ToolCallRecord toolCallOf(JsonElement entry)
    {
        var data = entry.GetProperty("data");

        return new(textOf(data, "tool"), textOf(data, "access"), textOf(data, "decision"), textOf(data, "status"));
    }

    private static string textOf(JsonElement data, string name) => data.GetProperty(name).GetString()!;
}
