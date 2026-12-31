using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Abstractions.Coding;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Models.Coding;
using MTPR.Agent.Core.Parsers;

namespace MTPR.Agent.Core.Tools;

/// <summary>
/// Runs the tests of the solution or a project and reports the failed tests. Every run is kept as evidence of the task.
/// A run with a filter helps to investigate, but it does not verify a change.
/// </summary>
public sealed partial class RunTestsTool(
    IPathPolicy pathPolicy,
    ICommandRunner commandRunner,
    IApprovalService approvalService,
    string workspaceRoot,
    CodingSession session,
    ITestFailureParser parser,
    IBuildDiagnosticParser buildParser,
    IReviewChangeInputCollector? coverageInputCollector = null) : DotnetCommandTool(
        new(
            "run_tests",
            "Runs 'dotnet test' and lists failed tests. The optional target is a solution or project path."
            + " The optional filter is a test filter expression, such as 'FullyQualifiedName~OrderTests'. A filtered run helps to investigate"
            + " a failure, but only a run without a filter verifies a change. Requires user approval.",
            ToolJson.Schema(testSchema)),
        "test",
        pathPolicy,
        commandRunner,
        approvalService,
        workspaceRoot)
{
    private const string testSchema =
        """
        {
          "type": "object",
          "properties": {
            "target": { "type": "string" },
            "filter": { "type": "string" }
          },
          "additionalProperties": false
        }
        """;

    private const int maxItems = 30;
    private const int maxRecordedTests = 200;
    private string? coverageDirectory;
    private ReviewChangeInput? beforeTests;
    private string filter = string.Empty;

    /// <inheritdoc />
    protected override string? FindProblem(ToolCall call)
    {
        var requested = filterOf(call);

        // The command line of .NET passes a filter on to the build as a property in quotes. A double quote ends it, and what follows sets
        // other properties, which can run any command. A value with '@' in front is the name of a file with options, and one with a hyphen
        // in front is an option.
        return requested.Contains('"') || requested.StartsWith('@') || requested.StartsWith('-')
            ? "A test filter holds no double quote and does not start with '@' or '-'."
                + " Name the tests by a part of their name, such as 'FullyQualifiedName~OrderTests'."
            : null;
    }

    /// <inheritdoc />
    protected override void Configure(ToolCall call, List<string> arguments)
    {
        filter = filterOf(call);

        if (filter.Length > 0)
        {
            arguments.AddRange(["--filter", filter]);
        }
    }

    /// <inheritdoc />
    protected override async Task PrepareAsync(List<string> arguments, CancellationToken cancellationToken)
    {
        if (coverageInputCollector is null)
        {
            return;
        }

        coverageDirectory = Path.Combine(Path.GetTempPath(), "mtpr-coverage", Guid.NewGuid().ToString("N"));

        if (filter.Length > 0)
        {
            // A filtered run verifies nothing, so it needs the names of its tests but no coverage.
            arguments.AddRange(["--logger", "trx", "--results-directory", coverageDirectory]);
            return;
        }

        session.RecordTests(false, 0);
        beforeTests = null;
        arguments.AddRange(["--collect", "XPlat Code Coverage", "--logger", "trx", "--results-directory", coverageDirectory]);
        try
        {
            beforeTests = await coverageInputCollector.CollectAsync(WorkspaceRoot, cancellationToken);
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            beforeTests = null;
        }
    }

    /// <inheritdoc />
    protected override async Task<bool> RecordAsync(string target, CommandResult result, CancellationToken cancellationToken)
    {
        if (filter.Length > 0)
        {
            // The verification results of the session stay as they are: only a run of every test can replace them.
            var filteredCount = countTests(result.Output);
            var filteredSucceeded = result.ExitCode == 0 && filteredCount > 0;

            keepAsEvidence(target, result, filteredSucceeded, filteredCount);

            return filteredSucceeded;
        }

        var succeeded = Record(target, result);

        keepAsEvidence(target, result, succeeded, session.TestCount);

        if (!succeeded || coverageInputCollector is null || beforeTests is null || coverageDirectory is null)
        {
            return succeeded;
        }

        try
        {
            var afterTests = await coverageInputCollector.CollectAsync(WorkspaceRoot, cancellationToken);
            if (beforeTests.StagedDiff != afterTests.StagedDiff || beforeTests.WorkingTreeDiff != afterTests.WorkingTreeDiff
                || beforeTests.CommittedDiff != afterTests.CommittedDiff || !beforeTests.UntrackedFiles.SequenceEqual(afterTests.UntrackedFiles))
            {
                return succeeded;
            }

            var reports = new List<string>();
            var attachmentPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var resultFiles = Directory.GetFiles(coverageDirectory, "*.trx", SearchOption.TopDirectoryOnly);
            var executedRuns = 0;
            foreach (var resultFile in resultFiles)
            {
                var resultDocument = XDocument.Load(resultFile);
                var ns = resultDocument.Root!.Name.Namespace;
                var summary = resultDocument.Root.Element(ns + "ResultSummary")!;
                var counters = summary.Element(ns + "Counters")!;
                if (!int.TryParse((string?)counters.Attribute("total"), out var total)
                    || !int.TryParse((string?)counters.Attribute("notExecuted"), out var notExecuted)
                    || total < 0 || notExecuted < 0 || notExecuted > total)
                {
                    return succeeded;
                }

                if (total == notExecuted)
                {
                    continue;
                }

                executedRuns++;
                var deployment = (string?)resultDocument.Root.Element(ns + "TestSettings")?.Element(ns + "Deployment")?.Attribute("runDeploymentRoot");
                var attachments = summary.Descendants(ns + "Collector")
                    .Where(element => string.Equals((string?)element.Attribute("uri"), "datacollector://microsoft/CoverletCodeCoverage/1.0", StringComparison.OrdinalIgnoreCase))
                    .Descendants(ns + "A")
                    .Select(element => (string?)element.Attribute("href"))
                    .Where(path => path is not null && coverageFilePattern().IsMatch(Path.GetFileName(path)))
                    .ToList();
                if (string.IsNullOrWhiteSpace(deployment) || attachments.Count != 1)
                {
                    return succeeded;
                }

                var path = Path.GetFullPath(Path.Combine(coverageDirectory, deployment, "In", attachments[0]!));
                var relativePath = Path.GetRelativePath(coverageDirectory, path);
                if (Path.IsPathRooted(relativePath) || relativePath == ".." || relativePath.StartsWith($"..{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                    || !attachmentPaths.Add(path) || !File.Exists(path) || new FileInfo(path).Length > 16 * 1024 * 1024)
                {
                    return succeeded;
                }

                reports.Add(await File.ReadAllTextAsync(path, cancellationToken));
            }

            if (executedRuns > 0 && executedRuns == totalPattern().Count(result.Output))
            {
                session.SetTestCoverage(new CoverageEvidence(afterTests, reports));
            }
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            session.SetTestCoverage(null);
        }

        return succeeded;
    }

    /// <inheritdoc />
    protected override void CleanUp()
    {
        if (coverageDirectory is null)
        {
            return;
        }

        try
        {
            // The session holds what the task needs of the results, and those of a large solution take tens of megabytes for every run.
            Directory.Delete(coverageDirectory, recursive: true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // A run that did not get as far as its tests left none, and a program that a test started can still hold one of the files.
            // Neither says anything about the tests.
        }
    }

    /// <inheritdoc />
    protected override bool Record(string target, CommandResult result)
    {
        var count = countTests(result.Output);
        var succeeded = result.ExitCode == 0 && count > 0;

        session.RecordTests(succeeded, count, target);

        return succeeded;
    }

    /// <inheritdoc />
    protected override string Diagnose(string output)
    {
        var failures = parser.Parse(output);
        var errors = buildParser.Parse(output).Where(diagnostic => diagnostic.IsError).ToList();
        var builder = new StringBuilder();

        if (errors.Count > 0)
        {
            builder.AppendLine(CultureInfo.InvariantCulture, $"The tests did not compile. {errors.Count} compilation error(s):");

            foreach (var error in errors.Take(maxItems))
            {
                builder.AppendLine(error.ToString());
            }
        }

        if (failures.Count > 0)
        {
            builder.AppendLine(CultureInfo.InvariantCulture, $"{failures.Count} failed test(s):");

            foreach (var failure in failures.Take(maxItems))
            {
                builder.AppendLine(CultureInfo.InvariantCulture, $"- {failure.Name}: {failure.Message}");
            }
        }

        if (builder.Length == 0 && countTests(output) == 0)
        {
            return $"No tests were executed.{Environment.NewLine}{output}";
        }

        return builder.Length > 0 ? builder.ToString().TrimEnd() : output;
    }

    /// <inheritdoc />
    protected override ToolResult AddDetails(ToolResult result, string output) => result with
    {
        Diagnostics = List(buildParser.Parse(output)),
        Tests = summarize(output)
    };

    private static string filterOf(ToolCall call) => ToolJson.GetOptionalString(call.Arguments, "filter", string.Empty).Trim();

    private TestSummary? summarize(string output)
    {
        if (sumMatches(totalPattern(), output) == 0)
        {
            return null;
        }

        return new(
            countTests(output),
            sumMatches(failedPattern(), output),
            sumMatches(skippedPattern(), output),
            [.. parser.Parse(output).Take(maxItems)]);
    }

    // The result files name every test with its outcome and say which test a name stands for. Without them only the names of the failed tests are
    // known, from the output.
    private void keepAsEvidence(string target, CommandResult result, bool succeeded, int testCount)
    {
        var outcomes = (coverageDirectory is null ? null : TrxTestOutcomeReader.Read(coverageDirectory, WorkspaceRoot))
            ?? new TestOutcomes([], [.. parser.Parse(result.Output).Select(failure => failure.Name)], [], []);

        session.RecordTestRun(
            new(
                session.ChangedPaths.Count,
                target,
                filter,
                succeeded,
                testCount,
                [.. outcomes.Failed.Distinct(StringComparer.Ordinal).Take(maxRecordedTests)])
            {
                FailedIdentities = [.. outcomes.FailedIdentities.Take(maxRecordedTests)]
            },
            outcomes.Passed,
            outcomes.PassedIdentities);
    }

    [GeneratedRegex(@"\bTotal(?: tests)?:\s*(?<count>\d+)", RegexOptions.IgnoreCase)]
    private static partial Regex totalPattern();

    [GeneratedRegex(@"\bSkipped:\s*(?<count>\d+)", RegexOptions.IgnoreCase)]
    private static partial Regex skippedPattern();

    [GeneratedRegex(@"\bFailed:\s*(?<count>\d+)", RegexOptions.IgnoreCase)]
    private static partial Regex failedPattern();

    [GeneratedRegex(@"^coverage\.cobertura(?:\[\d+\])?\.xml$", RegexOptions.IgnoreCase)]
    private static partial Regex coverageFilePattern();

    private static int countTests(string output) =>
        Math.Max(0, sumMatches(totalPattern(), output) - sumMatches(skippedPattern(), output));

    private static int sumMatches(Regex pattern, string output) =>
        pattern
            .Matches(output)
            .Sum(match => int.Parse(match.Groups["count"].Value, CultureInfo.InvariantCulture));
}
