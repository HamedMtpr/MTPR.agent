using System.Globalization;
using System.Text.Json.Nodes;
using MTPR.Agent.Core.Abstractions.Agents;
using MTPR.Agent.Core.Builders;
using MTPR.Agent.Core.Exceptions;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Models.Agents;
using MTPR.Agent.Core.Models.Monitoring;
using MTPR.Agent.Core.Models.Repositories;
using MTPR.Agent.Core.Models.Security;
using MTPR.Agent.Core.Options;
using MTPR.Agent.Core.Security;

namespace MTPR.Agent.Core.Monitoring;

/// <summary>
/// Follows one runner: it keeps the budget of the runner, removes secrets from the execution log and adds the counts of the runner to it,
/// and writes everything that happens to the audit log and to the metrics.
/// The parts of the agent that are watched report to it, so that each of them reports in one place.
/// </summary>
internal sealed class RunMonitor : IAgentLogger, IRunMonitor
{
    private const int maxAuditTextCharacters = 2_000;

    private readonly IAgentLogger logger;
    private readonly RunBudget budget;
    private readonly AuditTrail trail;
    private readonly AgentTelemetry telemetry;
    private readonly SecretRedactor redactor;
    private readonly ToolCallDetails details;
    private readonly TimeProvider timeProvider;
    private readonly string currency;
    private int iteration;

    /// <param name="logger">Receives the execution log of the runner, without secrets.</param>
    /// <param name="options">The limits, the prices, the audit log, the metrics and the secrets.</param>
    public RunMonitor(IAgentLogger logger, ProductionOptions options)
    {
        this.logger = logger;
        Run = Guid.NewGuid().ToString("N");
        budget = new(options.Limits, options.Pricing, options.TimeProvider);
        trail = new(options.AuditLog, options.Secrets, options.TimeProvider, Run);
        telemetry = options.Telemetry;
        redactor = options.Secrets;
        details = new(options.Secrets);
        timeProvider = options.TimeProvider;
        currency = options.Pricing.Currency;
    }

    /// <summary>
    /// Gets the identifier that the entries of this runner carry in the audit log.
    /// </summary>
    public string Run { get; }

    /// <summary>
    /// Gets the clock that measures how long something took.
    /// </summary>
    public TimeProvider TimeProvider => timeProvider;

    /// <inheritdoc />
    public Exception? AuditFailure => trail.Failure;

    /// <inheritdoc />
    public void Log(AgentEvent agentEvent)
    {
        // Whoever shows the run while it works reads the counts here and does not count the events: a composite call has the events of a call
        // and is not counted, and the model calls of a review are counted and have no events.
        var redacted = agentEvent with
        {
            Message = redactor.Redact(agentEvent.Message),
            Counts = budget.Counts,
            Call = agentEvent.Call is null ? null : details.Prepare(agentEvent.Call)
        };

        iteration = redacted.Iteration;
        trail.Write(
            $"event.{redacted.Kind}",
            new JsonObject { ["iteration"] = redacted.Iteration, ["message"] = shorten(redacted.Message) });
        logger.Log(redacted);
    }

    /// <summary>
    /// Adds an event of the iteration that is running to the execution log, with the tool call that it is about when there is one.
    /// </summary>
    public void Report(AgentEventKind kind, string message, ToolCallReport? call = null) => Log(new(kind, iteration, message) { Call = call });

    /// <exception cref="IOException">An entry of the runner is missing in the audit log, so it does nothing more.</exception>
    public void EnsureAudited() => trail.EnsureComplete();

    /// <exception cref="IOException">An entry of the runner is missing in the audit log.</exception>
    /// <exception cref="ResourceLimitException">A limit of the runner is used up.</exception>
    public void EnsureModelCallAllowed()
    {
        EnsureAudited();
        budget.EnsureModelCallAllowed();
    }

    /// <exception cref="IOException">An entry of the runner is missing in the audit log.</exception>
    /// <exception cref="ResourceLimitException">A limit of the runner is used up.</exception>
    public void EnsureToolCallAllowed()
    {
        EnsureAudited();
        budget.EnsureToolCallAllowed();
    }

    /// <param name="model">The model that answered.</param>
    /// <param name="usage">The tokens of the call.</param>
    /// <param name="estimated">Whether the tokens are estimated, because the provider reported none.</param>
    /// <param name="duration">How long the call took.</param>
    /// <param name="purpose">What the call was for; <see langword="null"/> when nobody said.</param>
    public void ModelCalled(string model, TokenUsage usage, bool estimated, TimeSpan duration, string? purpose = null)
    {
        var cost = budget.RecordModelCall(model, usage, estimated, duration);
        var data = new JsonObject
        {
            ["model"] = model,
            ["promptTokens"] = usage.PromptTokens,
            ["completionTokens"] = usage.CompletionTokens,
            ["estimated"] = estimated,
            ["cost"] = cost,
            ["currency"] = currency,
            ["durationMs"] = milliseconds(duration)
        };

        // What a provider does not report is left out, and not written as zero: a reader cannot tell a zero that was reported from one that was not.
        add(data, "purpose", purpose);
        add(data, "cachedPromptTokens", usage.CachedPromptTokens);
        add(data, "reasoningTokens", usage.ReasoningTokens);

        telemetry.RecordModelCall(model, usage, cost, currency, duration);
        trail.Write("model.called", data);
    }

    public void ModelFailed(string model, string error, TimeSpan duration)
    {
        budget.RecordModelFailure(duration);
        telemetry.RecordModelFailure(model, duration);
        trail.Write(
            "model.failed",
            new JsonObject { ["model"] = model, ["error"] = shorten(error), ["durationMs"] = milliseconds(duration) });
    }

    public void ModelRetried(string model, int attempt, TimeSpan delay, string reason)
    {
        budget.RecordModelRetry();
        telemetry.RecordModelRetry(model);
        Report(
            AgentEventKind.ModelRetried,
            string.Create(
                CultureInfo.InvariantCulture,
                $"Attempt {attempt} of the model call failed: {reason} The call is tried again in {delay.TotalSeconds:0.###} seconds."));
    }

    /// <param name="call">The call. A step of a composite call names the composite call as its parent.</param>
    /// <param name="evaluation">What the permissions decided about the call.</param>
    /// <param name="result">The result of the call.</param>
    /// <param name="duration">How long the call took.</param>
    /// <param name="composite">
    /// Whether the call is the call of a composite tool. Its steps count by themselves, so the call itself is recorded but not counted:
    /// counted again, the limit and the time of the tool calls would count its steps twice.
    /// </param>
    public void ToolCalled(ToolCall call, PermissionEvaluation evaluation, ToolResult result, TimeSpan duration, bool composite = false)
    {
        if (!composite)
        {
            budget.RecordToolCall(call.Name, result.Status, duration);
            telemetry.RecordToolCall(call.Name, result.Status, evaluation, duration);
        }

        var data = new JsonObject
        {
            ["call"] = call.Id,
            ["tool"] = call.Name,
            ["arguments"] = shorten(call.Arguments.GetRawText()),
            ["access"] = evaluation.Access.ToString(),
            ["decision"] = evaluation.Decision.ToString(),
            ["reason"] = evaluation.Reason,
            ["status"] = result.Status.ToString(),
            ["resultCharacters"] = result.Content.Length,
            ["durationMs"] = milliseconds(duration)
        };

        // The parent and its children are written as such, so that a reader of the log counts every step once.
        add(data, "parent", call.ParentId);

        if (composite)
        {
            data["composite"] = true;
        }

        trail.Write("tool.called", data);
    }

    /// <summary>
    /// Prepares the description of what the user is asked to approve: without secrets, and without characters that a screen does not show.
    /// </summary>
    public string PrepareForApproval(string description) => details.PrepareForApproval(description);

    /// <summary>
    /// Prepares the changes that the user is asked to approve: without secrets, and not longer than a person reads.
    /// </summary>
    public IReadOnlyList<FileChange> PrepareForApproval(IReadOnlyList<FileChange> changes) => details.PrepareForApproval(changes);

    public void ApprovalAnswered(string action, string details, PermissionDecision decision, bool approved)
    {
        trail.Write(
            "approval.answered",
            new JsonObject
            {
                ["action"] = action,
                ["details"] = shorten(details),
                ["decidedBy"] = decision == PermissionDecision.Ask ? "user" : "permissions",
                ["approved"] = approved
            });
    }

    public void CommandExecuted(string program, IReadOnlyList<string> arguments, string workingDirectory, int? exitCode, TimeSpan duration)
    {
        budget.RecordCommand(duration);
        telemetry.RecordCommand(program, exitCode == 0, duration);
        trail.Write(
            "command.executed",
            new JsonObject
            {
                ["program"] = program,
                ["arguments"] = shorten(string.Join(' ', arguments)),
                ["workingDirectory"] = workingDirectory,
                ["exitCode"] = exitCode,
                ["durationMs"] = milliseconds(duration)
            });
    }

    /// <inheritdoc />
    public RunReport Complete(AgentResult result)
    {
        var report = budget.CreateReport();

        telemetry.RecordRun(result.Status, report.Duration);
        trail.Write(
            "run.completed",
            new JsonObject
            {
                ["status"] = result.Status.ToString(),
                ["summary"] = shorten(result.Summary),
                ["iterations"] = result.Iterations,
                ["modelCalls"] = report.ModelCalls,
                ["modelRetries"] = report.ModelRetries,
                ["promptTokens"] = report.PromptTokens,
                ["completionTokens"] = report.CompletionTokens,
                ["cost"] = report.Cost,
                ["currency"] = report.Currency,
                ["toolCalls"] = report.ToolCalls,
                ["commands"] = report.Commands,
                ["durationMs"] = milliseconds(report.Duration)
            });

        return report;
    }

    private static long milliseconds(TimeSpan duration) => (long)duration.TotalMilliseconds;

    private static void add(JsonObject data, string name, string? value)
    {
        if (value is not null)
        {
            data[name] = value;
        }
    }

    private static void add(JsonObject data, string name, int? value)
    {
        if (value is not null)
        {
            data[name] = value;
        }
    }

    private static string shorten(string text) => ContextText.Shorten(text, maxAuditTextCharacters);
}
