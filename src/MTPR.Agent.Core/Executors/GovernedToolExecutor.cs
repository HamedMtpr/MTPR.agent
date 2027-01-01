using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Builders;
using MTPR.Agent.Core.Exceptions;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Models.Agents;
using MTPR.Agent.Core.Models.Security;
using MTPR.Agent.Core.Monitoring;
using MTPR.Agent.Core.Runners;
using MTPR.Agent.Core.Security;

namespace MTPR.Agent.Core.Executors;

/// <summary>
/// Stands in front of every tool call of a runner. A call runs only when the budget of the runner allows another call
/// and the permissions allow this one; a call that the permissions leave to the user is approved first.
/// The result leaves without the secrets that the host knows and within the limit for one result, and the call is reported.
/// A call during which the audit log did not take an entry has no result: the run ends there.
/// </summary>
internal sealed class GovernedToolExecutor(
    IToolExecutor inner,
    IToolRegistry registry,
    PermissionEvaluator evaluator,
    PermissionScope scope,
    IApprovalService user,
    RunMonitor monitor,
    SecretRedactor redactor,
    int? maxOutputCharacters) : IToolExecutor
{
    // The user approves the call with everything that it was given, so the limit is one that only a call with a whole file in it exceeds.
    private const int maxApprovalArgumentCharacters = 10_000;

    /// <inheritdoc />
    /// <exception cref="ResourceLimitException">A limit of the runner is used up.</exception>
    /// <exception cref="IOException">An entry of the runner is missing in the audit log.</exception>
    public async Task<ToolResult> ExecuteAsync(ToolCall call, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(call);
        monitor.EnsureToolCallAllowed();

        var started = monitor.TimeProvider.GetTimestamp();
        var evaluation = evaluator.Evaluate(call);

        // A tool that does not exist cannot run, so the permissions refuse nothing here and the user is not asked to approve it.
        // The call goes on to the answer that names the tools that exist, which is what its model needs to read.
        if (registry.Find(call.Name) is null)
        {
            evaluation = evaluation with { Decision = PermissionDecision.Allow, Reason = "No tool has this name, so the permissions decide nothing about the call." };
        }

        (var result, evaluation) = await authorizeAndExecuteAsync(call, evaluation, cancellationToken);

        result = result with { Content = BoundedOutput.Shorten(redactor.Redact(result.Content), maxOutputCharacters) };
        monitor.ToolCalled(call, evaluation, result, monitor.TimeProvider.GetElapsedTime(started), registry.Find(call.Name) is ICompositeTool);

        // A tool answers whatever goes wrong inside it with a failed result, also a command or an approval that the audit log did not take.
        // The model could do nothing about that, and the run must not go on without the entry.
        monitor.EnsureAudited();

        return result;
    }

    /// <returns>The result of the call, and what was decided about it in the end.</returns>
    private async Task<(ToolResult Result, PermissionEvaluation Evaluation)> authorizeAndExecuteAsync(
        ToolCall call,
        PermissionEvaluation evaluation,
        CancellationToken cancellationToken)
    {
        if (evaluation.Decision == PermissionDecision.Deny)
        {
            return (refused(call, evaluation), evaluation);
        }

        var decision = evaluation.Decision;

        // A built-in tool that changes something asks by itself and says exactly what it is about to do. Any other call is asked for here.
        if (decision == PermissionDecision.Ask && !PermissionEvaluator.AsksItself(call, evaluation))
        {
            var approved = await user.RequestApprovalAsync(call.Name, monitor.PrepareForApproval(describe(call)), cancellationToken);

            monitor.ApprovalAnswered(call.Name, describe(call), decision, approved);

            if (!approved)
            {
                return (denied(call, $"The user denied the call of '{call.Name}'."), evaluation);
            }

            decision = PermissionDecision.Allow;
        }

        using (scope.Enter(call.Name, decision))
        {
            var result = await inner.ExecuteAsync(call, cancellationToken);

            // The tool learned only that its change was not approved. When a rule for one of the files said so, the model has to read that and not that the user did.
            return result.Status == ToolStatus.Denied && scope.Current!.Restriction is { Decision: PermissionDecision.Deny } restriction
                ? (refused(call, restriction), restriction)
                : (result, evaluation);
        }
    }

    private ToolResult refused(ToolCall call, PermissionEvaluation evaluation) => denied(
        call,
        $"The permissions do not allow this call. {evaluation.Reason} Do not repeat the call; go on without it, or say what you need it for.");

    private ToolResult denied(ToolCall call, string reason)
    {
        monitor.Report(AgentEventKind.PermissionDenied, $"{call.Name} ({call.Id}): {reason}", ToolCallReport.Of(call));

        return new(call.Id, ToolStatus.Denied, reason);
    }

    private static string describe(ToolCall call) =>
        $"Call the tool '{call.Name}' with the arguments {ContextText.Shorten(call.Arguments.GetRawText(), maxApprovalArgumentCharacters)}.";
}
