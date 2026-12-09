using System.Diagnostics.Metrics;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Models.Agents;
using MTPR.Agent.Core.Models.Security;

namespace MTPR.Agent.Core.Monitoring;

/// <summary>
/// Publishes measurements of the agent through the metrics of .NET, under the meter <see cref="MeterName"/>.
/// A host collects them with a listener or an exporter of its choice; without one, measuring costs next to nothing.
/// </summary>
public sealed class AgentTelemetry : IDisposable
{
    /// <summary>
    /// The name of the meter that the instruments belong to.
    /// </summary>
    public const string MeterName = "MTPR.Agent";

    private const string seconds = "s";

    private readonly Counter<long> runs;
    private readonly Histogram<double> runDuration;
    private readonly Counter<long> modelCalls;
    private readonly Histogram<double> modelDuration;
    private readonly Counter<long> modelTokens;
    private readonly Counter<double> modelCost;
    private readonly Counter<long> modelRetries;
    private readonly Counter<long> toolCalls;
    private readonly Histogram<double> toolDuration;
    private readonly Counter<long> commands;
    private readonly Histogram<double> commandDuration;
    private readonly Counter<long> permissionDecisions;

    /// <summary>
    /// Creates the instruments under a meter of their own with the name <see cref="MeterName"/>.
    /// </summary>
    public AgentTelemetry()
    {
        Meter = new(MeterName);
        runs = Meter.CreateCounter<long>("mtpr.agent.runs", description: "Runs that ended, by status.");
        runDuration = Meter.CreateHistogram<double>("mtpr.agent.run.duration", seconds, "How long a runner worked until a run ended.");
        modelCalls = Meter.CreateCounter<long>("mtpr.agent.model.calls", description: "Model calls, by model and outcome.");
        modelDuration = Meter.CreateHistogram<double>("mtpr.agent.model.duration", seconds, "How long a model call took, including the waits between attempts.");
        modelTokens = Meter.CreateCounter<long>("mtpr.agent.model.tokens", description: "Tokens of model calls, by model and direction.");
        modelCost = Meter.CreateCounter<double>("mtpr.agent.model.cost", description: "The price of the tokens of model calls, by model and currency.");
        modelRetries = Meter.CreateCounter<long>("mtpr.agent.model.retries", description: "Model calls that were tried again after a failure.");
        toolCalls = Meter.CreateCounter<long>("mtpr.agent.tool.calls", description: "Tool calls, by tool and status.");
        toolDuration = Meter.CreateHistogram<double>("mtpr.agent.tool.duration", seconds, "How long a tool call took.");
        commands = Meter.CreateCounter<long>("mtpr.agent.commands", description: "External commands, by program and outcome.");
        commandDuration = Meter.CreateHistogram<double>("mtpr.agent.command.duration", seconds, "How long an external command took.");
        permissionDecisions = Meter.CreateCounter<long>("mtpr.agent.permission.decisions", description: "Decisions about tool calls, by decision and access.");
    }

    /// <summary>
    /// Gets the instruments that every host shares unless it creates its own.
    /// </summary>
    public static AgentTelemetry Default { get; } = new();

    /// <summary>
    /// Gets the meter of the instruments, so that a listener can follow exactly these instruments.
    /// </summary>
    public Meter Meter { get; }

    /// <summary>
    /// Releases the meter. Its instruments publish nothing afterwards.
    /// </summary>
    public void Dispose() => Meter.Dispose();

    internal void RecordRun(AgentStatus status, TimeSpan duration)
    {
        var tag = new KeyValuePair<string, object?>("status", status.ToString());

        runs.Add(1, tag);
        runDuration.Record(duration.TotalSeconds, tag);
    }

    internal void RecordModelCall(string model, TokenUsage usage, decimal? cost, string currency, TimeSpan duration)
    {
        var tag = new KeyValuePair<string, object?>("model", model);

        modelCalls.Add(1, tag, new("outcome", "answered"));
        modelDuration.Record(duration.TotalSeconds, tag);
        modelTokens.Add(usage.PromptTokens, tag, new("direction", "input"));
        modelTokens.Add(usage.CompletionTokens, tag, new("direction", "output"));
        modelCost.Add((double)(cost ?? 0), tag, new("currency", currency));
    }

    internal void RecordModelFailure(string model, TimeSpan duration)
    {
        var tag = new KeyValuePair<string, object?>("model", model);

        modelCalls.Add(1, tag, new("outcome", "failed"));
        modelDuration.Record(duration.TotalSeconds, tag);
    }

    internal void RecordModelRetry(string model) =>
        modelRetries.Add(1, new KeyValuePair<string, object?>("model", model));

    internal void RecordToolCall(string tool, ToolStatus status, PermissionEvaluation evaluation, TimeSpan duration)
    {
        var tag = new KeyValuePair<string, object?>("tool", tool);

        toolCalls.Add(1, tag, new("status", status.ToString()));
        toolDuration.Record(duration.TotalSeconds, tag);
        permissionDecisions.Add(1, new("decision", evaluation.Decision.ToString()), new("access", evaluation.Access.ToString()));
    }

    internal void RecordCommand(string program, bool succeeded, TimeSpan duration)
    {
        var tag = new KeyValuePair<string, object?>("program", program);

        commands.Add(1, tag, new("outcome", succeeded ? "succeeded" : "failed"));
        commandDuration.Record(duration.TotalSeconds, tag);
    }
}
