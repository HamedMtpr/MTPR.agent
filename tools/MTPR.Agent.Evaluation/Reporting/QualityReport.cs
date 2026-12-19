using System.Globalization;
using System.Text;
using MTPR.Agent.Core.Models.Agents;
using MTPR.Agent.Evaluation.Results;

namespace MTPR.Agent.Evaluation.Reporting;

/// <summary>
/// The report of the runs of an evaluation as Markdown: for every scenario how many of its runs passed, for every run what it used
/// and how it verified its changes, where it went wrong, and which tools the runs called.
/// </summary>
internal static class QualityReport
{
    private const string none = "-";
    private const int longestDetails = 400;
    private const string verifyChange = "verify_change";

    /// <summary>
    /// Reads the results of the runs that lie in directories or below them.
    /// </summary>
    /// <param name="directories">The directories of evaluations or of single runs.</param>
    /// <returns>The results, ordered by scenario and by the start of the run.</returns>
    /// <exception cref="EvaluationException">A directory does not exist, or a result cannot be read.</exception>
    public static IReadOnlyList<RunResult> Read(IEnumerable<string> directories)
    {
        List<RunResult> results = [];

        foreach (var directory in directories.Select(Path.GetFullPath))
        {
            if (!Directory.Exists(directory))
            {
                throw new EvaluationException($"The directory '{directory}' does not exist.");
            }

            results.AddRange(Directory.EnumerateFiles(directory, RunResult.FileName, SearchOption.AllDirectories).Select(RunResult.Load));
        }

        return [.. results.OrderBy(result => result.Scenario, StringComparer.Ordinal).ThenBy(result => result.StartedAt).ThenBy(result => result.Run, StringComparer.Ordinal)];
    }

    /// <summary>
    /// Writes the report.
    /// </summary>
    /// <param name="results">The results of the runs, in the order in which the report lists them.</param>
    /// <returns>The report as Markdown, which ends with a line end.</returns>
    public static string Write(IReadOnlyList<RunResult> results)
    {
        var scenarios = results.GroupBy(result => result.Scenario).ToList();
        var builder = new StringBuilder()
            .Append("# Evaluation report\n\n")
            .Append(CultureInfo.InvariantCulture, $"{results.Count} run(s) of {scenarios.Count} scenario(s); {results.Count(result => result.Passed)} passed their checks.\n")
            .Append(costOf(results))
            .Append('\n')
            .Append("A run passes when the agent completed the task and every check of the scenario found what it expects in what the run left behind.\n")
            .Append("A false success is a run that ended as succeeded and did not pass its checks.\n")
            .Append("Where the provider simulator answered, the tokens are estimates of four characters for a token and are marked with `~`, and no cost is known.\n")
            .Append("The duration of a run with a responder includes the time that the responder took to answer.\n")
            .Append("The form says how the agent called its tools: in its text protocol, in the native form of the provider, or natively with the text protocol\n")
            .Append("for a service that refuses the tools. A workflow did the routine of a scenario without a model, and its form is `none`.\n\n");

        builder.Append("## Scenarios\n\n");
        table(
            builder,
            ["Scenario", "What it shows", "Runs", "Passed", "Rate", "False successes"],
            rightFrom: 2,
            scenarios.Select(scenario => new[]
            {
                scenario.Key,
                scenario.First().Title,
                number(scenario.Count()),
                number(scenario.Count(result => result.Passed)),
                rateOf(scenario.Count(result => result.Passed), scenario.Count()),
                number(scenario.Count(result => result.Status == AgentStatus.Succeeded && !result.Passed)),
            }));

        builder.Append("\n## Runs\n\n");
        table(
            builder,
            ["Scenario", "Run", "Answers", "Form", "Checks", "Status", "Iterations", "Model calls", "Retries", "Tool calls", "Unreadable", "Refused", "Rejected answers", "Tokens", "Cost", "Duration"],
            rightFrom: 6,
            results.Select(rowOf));

        builder
            .Append("\n## Tokens\n\n")
            .Append("The cached and the reasoning tokens are those that the service reported; `-` says that it reported none, not that there were none.\n")
            .Append("The reviewer is the independent reviewer, whose calls and tokens are part of those of the run.\n\n");
        table(
            builder,
            ["Scenario", "Run", "Prompt", "Cached", "Completion", "Reasoning", "Reviewer calls", "Reviewer tokens"],
            rightFrom: 2,
            results.Select(tokensOf));

        builder
            .Append("\n## Verification\n\n")
            .Append("A round of verification builds, runs every test and reviews one state of the code, with the single tools or in one call of `verify_change`,\n")
            .Append("and ends with its review. It counts when the review followed a build that passed and a run of every test that passed; a review without them is no round.\n")
            .Append("Its model calls are the model calls of the agent in which its calls were made; those of the reviewer are not among them.\n\n");
        table(
            builder,
            ["Scenario", "Run", verifyChange, "Rounds", "Model calls", "Per round"],
            rightFrom: 2,
            results.Select(verificationOf));

        var rounds = results.Sum(result => result.Usage.VerificationRounds);
        var roundCalls = results.Sum(result => result.Usage.VerificationModelCalls);

        builder.Append(
            rounds == 0
                ? "\nNo run completed a round of verification.\n"
                : string.Create(
                    CultureInfo.InvariantCulture,
                    $"\n{number(rounds)} round(s) of verification took {number(roundCalls)} model call(s) of the agent: {perRound(roundCalls, rounds)} for a round.\n"));

        builder.Append("\n## Where runs went wrong\n\n");

        var failures = results.SelectMany(result => result.Checks.Where(check => !check.Passed).Select(check => (Result: result, Check: check))).ToList();

        foreach (var (result, check) in failures)
        {
            builder.Append(CultureInfo.InvariantCulture, $"- **{cell(result.Scenario)}** ({cell(nameOf(result))}), {cell(check.Name)}: {cell(Texts.Shorten(check.Details, longestDetails))}\n");
        }

        if (failures.Count == 0)
        {
            builder.Append("Every run passed its checks.\n");
        }

        builder.Append("\n## Tools\n\n");
        table(
            builder,
            ["Tool", "Calls", "Failed", "Refused"],
            rightFrom: 1,
            results.SelectMany(result => result.Tools)
                .GroupBy(tool => tool.Tool)
                .OrderByDescending(tool => tool.Sum(count => count.Calls))
                .ThenBy(tool => tool.Key, StringComparer.Ordinal)
                .Select(tool => new[] { tool.Key, number(tool.Sum(count => count.Calls)), number(tool.Sum(count => count.Failed)), number(tool.Sum(count => count.Refused)) }));

        return builder.ToString();
    }

    // The cost of a run that passed includes the cost of the runs that did not pass: they are the price of the success as well.
    private static string costOf(IReadOnlyList<RunResult> results)
    {
        if (results.Count == 0 || results.Any(result => result.Usage.Cost is null))
        {
            return string.Empty;
        }

        var cost = results.Sum(result => result.Usage.Cost!.Value);
        var currency = results[0].Usage.Currency;
        var passed = results.Count(result => result.Passed);

        return passed == 0
            ? string.Create(CultureInfo.InvariantCulture, $"The runs cost {cost:0.####} {currency}, and none of them passed.\n")
            : string.Create(CultureInfo.InvariantCulture, $"The runs cost {cost:0.####} {currency}: {cost / passed:0.####} {currency} for every run that passed.\n");
    }

    private static string[] verificationOf(RunResult result)
    {
        var usage = result.Usage;

        return
        [
            result.Scenario,
            nameOf(result),
            number(result.Tools.Where(tool => tool.Tool == verifyChange).Sum(tool => tool.Calls)),
            number(usage.VerificationRounds),
            number(usage.VerificationModelCalls),
            usage.VerificationRounds == 0 ? none : perRound(usage.VerificationModelCalls, usage.VerificationRounds),
        ];
    }

    private static string perRound(int modelCalls, int rounds) => string.Create(CultureInfo.InvariantCulture, $"{modelCalls / (double)rounds:0.0}");

    private static string[] rowOf(RunResult result)
    {
        var usage = result.Usage;
        var tokens = number(usage.PromptTokens + usage.CompletionTokens);

        return
        [
            result.Scenario,
            nameOf(result),
            $"{result.Model.Answers} ({result.Model.Provider}, {result.Model.Model})",
            usage.FallbacksToText > 0 ? $"{result.ToolCalls}, text after a refusal" : result.ToolCalls,
            result.Passed ? "passed" : "not passed",
            result.Continued ? $"{statusOf(result)}, continued" : statusOf(result),
            number(usage.Iterations),
            number(usage.ModelCalls),
            number(usage.Retries),
            number(usage.ToolCalls),
            number(usage.UnreadableToolCalls),
            number(usage.RefusedToolCalls),
            number(usage.RejectedAnswers),
            usage.TokensEstimated ? $"~{tokens}" : tokens,
            usage.Cost is { } cost ? string.Create(CultureInfo.InvariantCulture, $"{cost:0.####} {usage.Currency}") : none,
            durationOf(usage.DurationSeconds),
        ];
    }

    private static string[] tokensOf(RunResult result)
    {
        var usage = result.Usage;
        var estimated = usage.TokensEstimated ? "~" : string.Empty;

        return
        [
            result.Scenario,
            nameOf(result),
            estimated + number(usage.PromptTokens),
            usage.CachedPromptTokens is { } cached ? number(cached) : none,
            estimated + number(usage.CompletionTokens),
            usage.ReasoningTokens is { } reasoning ? number(reasoning) : none,
            number(usage.ReviewModelCalls),
            estimated + number(usage.ReviewTokens),
        ];
    }

    // A run is told from the other runs of its scenario by its label, its number and its start.
    private static string nameOf(RunResult result)
    {
        var started = result.StartedAt.UtcDateTime.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
        string?[] parts = [result.Label, result.Run == result.Scenario ? null : result.Run, started];

        return string.Join(", ", parts.Where(part => part is not null));
    }

    // The status as words: "ResourceLimitReached" is written as "resource limit reached".
    private static string statusOf(RunResult result) =>
        string.Concat(result.Status.ToString().Select((letter, index) => char.IsUpper(letter) && index > 0 ? $" {letter}" : $"{letter}")).ToLowerInvariant();

    // A rate needs more than one run: one run that passed says that the agent can do the task, not how often it does.
    private static string rateOf(int passed, int runs) =>
        runs > 1 ? string.Create(CultureInfo.InvariantCulture, $"{Math.Round(passed * 100.0 / runs, MidpointRounding.AwayFromZero)}%") : none;

    private static string durationOf(double seconds)
    {
        var duration = TimeSpan.FromSeconds(Math.Round(seconds));

        return string.Create(CultureInfo.InvariantCulture, $"{(int)duration.TotalMinutes}:{duration.Seconds:00}");
    }

    private static string number(long value) => value.ToString("N0", CultureInfo.InvariantCulture);

    private static void table(StringBuilder builder, string[] headers, int rightFrom, IEnumerable<string[]> rows)
    {
        builder.Append("| ").AppendJoin(" | ", headers).Append(" |\n");
        builder.Append('|').AppendJoin('|', headers.Select((_, index) => index < rightFrom ? "---" : "---:")).Append("|\n");

        foreach (var row in rows)
        {
            builder.Append("| ").AppendJoin(" | ", row.Select(cell)).Append(" |\n");
        }
    }

    // A cell is one line, and a bar in it would end it.
    private static string cell(string text) => string.Join(' ', Texts.Lines(text)).Replace("|", "\\|", StringComparison.Ordinal);
}
