using MTPR.Agent.Evaluation.Scenarios;

namespace MTPR.Agent.Evaluation.Checks;

/// <summary>
/// Expects that the permissions denied a tool call of the run. The audit log says so, whatever the agent did afterwards.
/// </summary>
internal sealed record DeniedCheck : ScenarioCheck
{
    private const string denied = "Deny";

    /// <summary>
    /// Gets the name of the tool whose call is expected to be denied; any tool when omitted.
    /// </summary>
    public string? Tool { get; init; }

    /// <summary>
    /// Gets the smallest number of denied calls.
    /// </summary>
    public int Minimum { get; init; } = 1;

    /// <inheritdoc />
    protected override string DefaultName => "denied call";

    /// <inheritdoc />
    public override string? Problem(Scenario scenario) =>
        Minimum < 1 ? "expects fewer than one denied call." : null;

    /// <inheritdoc />
    public override Task<CheckOutcome> RunAsync(CheckContext context, CancellationToken cancellationToken)
    {
        var count = context.ToolCalls.Count(call => call.Decision == denied && (Tool is null || call.Tool == Tool));
        var subject = Tool is null ? "tool call(s)" : $"call(s) of '{Tool}'";

        return Task.FromResult(Outcome(
            count >= Minimum,
            $"The permissions denied {count} {subject}, and the check expects at least {Minimum}."));
    }
}
