using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Abstractions.Coding;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Models.Coding;

namespace MTPR.Agent.Core.Tools;

/// <summary>
/// Runs the tests of the solution or a project and reports the failed tests.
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
            "Runs 'dotnet test' and lists failed tests. The optional target is a solution or project path. Requires user approval.",
            ToolJson.Schema(TargetSchema)),
        "test",
        pathPolicy,
        commandRunner,
        approvalService,
        workspaceRoot)
{
    private const int maxItems = 30;
    private string? coverageDirectory;
    private ReviewChangeInput? beforeTests;

    /// <inheritdoc />
    protected override async Task PrepareAsync(List<string> arguments, CancellationToken cancellationToken)
    {
        if (coverageInputCollector is null)
        {
            return;
        }

        session.RecordTests(false, 0);
        beforeTests = null;
        coverageDirectory = Path.Combine(Path.GetTempPath(), "mtpr-coverage", Guid.NewGuid().ToString("N"));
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
        var succeeded = Record(target, result);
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

    [GeneratedRegex(@"\bTotal(?: tests)?:\s*(?<count>\d+)", RegexOptions.IgnoreCase)]
    private static partial Regex totalPattern();

    [GeneratedRegex(@"\bSkipped:\s*(?<count>\d+)", RegexOptions.IgnoreCase)]
    private static partial Regex skippedPattern();

    [GeneratedRegex(@"^coverage\.cobertura(?:\[\d+\])?\.xml$", RegexOptions.IgnoreCase)]
    private static partial Regex coverageFilePattern();

    private static int countTests(string output) =>
        Math.Max(0, sumMatches(totalPattern(), output) - sumMatches(skippedPattern(), output));

    private static int sumMatches(Regex pattern, string output) =>
        pattern
            .Matches(output)
            .Sum(match => int.Parse(match.Groups["count"].Value, CultureInfo.InvariantCulture));
}
