using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Models.Coding;
using MTPR.Agent.Core.Paths;

namespace MTPR.Agent.Core.Tools;

/// <summary>
/// Verifies the change of a task in one call: it builds the target with <c>build_project</c>, runs every test of the same target with
/// <c>run_tests</c>, and reviews the changes with <c>review_code</c>. Every step runs through the executor of every tool call, so it is allowed,
/// approved, limited and recorded on its own. The verification stops at the first step that fails, that is refused, or that leaves no evidence
/// in the session, and says which step and why. What decides is the evidence of the session and not the text of a step: a review that ran
/// is no approval when it is incomplete or found an error. A verified change is not a completed task: the completion criteria still decide.
/// A run that is cancelled while a step runs ends the call as cancelled, also when that step ended normally: the verification claims nothing then.
/// </summary>
/// <param name="session">Holds the evidence of the steps: the build, the test run and the review of the task.</param>
/// <param name="workspaceRoot">
/// The workspace whose file system decides whether the evidence of a step belongs to the target, however the call wrote it. Without it, a target
/// whose letters differ in case is another one.
/// </param>
public sealed class VerifyChangeTool(CodingSession session, string? workspaceRoot = null) : ICompositeTool
{
    /// <summary>
    /// The name of the tool.
    /// </summary>
    public const string Name = "verify_change";

    private const string build = "build_project";
    private const string tests = "run_tests";
    private const string review = "review_code";

    private static readonly IReadOnlyList<string> steps = [build, tests, review];

    /// <inheritdoc />
    public ToolDefinition Definition { get; } = new(
        Name,
        "Verifies the change in one call: builds the target with build_project, runs every test of the same target with run_tests,"
        + " and reviews the changes with review_code. It stops at the first step that fails, is refused or leaves no evidence,"
        + " and says which step and why. The optional target is a solution or project path, as for build_project: after a change"
        + " of source code, the test project that references the changed code. A verified change is not a completed task: call complete_task after it.",
        ToolJson.Schema(
            """
            {
              "type": "object",
              "properties": {
                "target": { "type": "string" }
              },
              "additionalProperties": false
            }
            """));

    /// <inheritdoc />
    public IReadOnlyList<string> StepNames => steps;

    /// <inheritdoc />
    public async Task<ToolResult> ExecuteAsync(ToolCall call, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(call);

        if (call.Steps is not { } dispatcher)
        {
            return new(
                call.Id,
                ToolStatus.Failed,
                "verify_change runs its steps through the runner of the agent, and no runner dispatched this call. Build, test and review with the single tools.");
        }

        var target = ToolJson.GetOptionalString(call.Arguments, "target", string.Empty);
        var targetArguments = target.Length == 0 ? new JsonObject() : new JsonObject { ["target"] = target };
        var places = new PathIdentity(workspaceRoot);
        var place = places.Of(target);
        var reports = new StringBuilder();
        string? failure = null;

        foreach (var (name, position) in steps.Select((name, index) => (name, index + 1)))
        {
            var arguments = name == review ? new JsonObject() : targetArguments;
            var step = new ToolCall(
                string.Create(CultureInfo.InvariantCulture, $"{call.Id}.{position}"),
                name,
                JsonElement.Parse(arguments.ToJsonString()));
            var result = await dispatcher.DispatchAsync(step, cancellationToken);

            // A step can end normally although the run was cancelled while it ran. A verification that was cancelled claims nothing, whatever
            // its step returned, and starts no further step: the runner ends the run as cancelled.
            cancellationToken.ThrowIfCancellationRequested();

            reports
                .AppendLine()
                .AppendLine(CultureInfo.InvariantCulture, $"{name} ({step.Id}): {result.Status}")
                .AppendLine(result.Content.TrimEnd());

            failure = result.Status switch
            {
                ToolStatus.Succeeded => missingEvidence(name, places, place),
                ToolStatus.Denied => $"{name} was refused, so the change could not be verified.",
                _ => $"{name} did not succeed.",
            };

            if (failure is not null)
            {
                break;
            }
        }

        // The steps run one after the other, so the evidence of an earlier step can be gone by the end: what counts is the state after the last step.
        failure ??= steps.Select(name => missingEvidence(name, places, place)).FirstOrDefault(problem => problem is not null) is { } lost
            ? $"After the review: {lost}"
            : null;

        return failure is null
            ? new(call.Id, ToolStatus.Succeeded, $"{verified(target)}{reports}")
            : new(call.Id, ToolStatus.Failed, $"Not verified: {failure} Fix the cause, and verify again.{reports}");
    }

    private string verified(string target) =>
        string.Create(CultureInfo.InvariantCulture, $"Verified: {(target.Length == 0 ? "the workspace" : $"'{target}'")} was built, its {session.TestCount} test(s) passed")
        + ", and the review found no error. The completion criteria still decide whether the task is complete.";

    // The text of a step says what it did; the session says what it proved. A step that succeeded without its evidence verified nothing.
    // The tools record the place of a target and not the way in which a call wrote it, so the places are compared.
    private string? missingEvidence(string step, PathIdentity places, string place) =>
        step switch
        {
            build => session.Build == VerificationState.Passed && places.Of(session.BuildTarget) == place
                ? null
                : "The build left no evidence of a successful build of the target.",
            tests => session.Tests == VerificationState.Passed && session.TestCount > 0 && places.Of(session.TestTarget) == place
                ? null
                : "The test run left no evidence that every test of the target ran and passed.",
            _ => reviewProblem(),
        };

    // A review that ran is a report, not an approval: it approves only when it is complete and found no error.
    private string? reviewProblem()
    {
        if (session.Review is not { } report)
        {
            return "The review left no report.";
        }

        if (report.IncompleteReasons is { Count: > 0 } reasons)
        {
            return $"The review is incomplete: {string.Join("; ", reasons)}";
        }

        var errors = report.Issues.Count(issue => issue.Severity == ReviewSeverity.Error);

        return errors == 0
            ? null
            : string.Create(CultureInfo.InvariantCulture, $"The review found {errors} error(s), which block the verification.");
    }
}
