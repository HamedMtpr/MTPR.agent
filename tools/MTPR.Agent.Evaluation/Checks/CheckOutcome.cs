namespace MTPR.Agent.Evaluation.Checks;

/// <summary>
/// What one check of a run found.
/// </summary>
/// <param name="Name">The name of the check.</param>
/// <param name="Passed">Whether the run left behind what the check expects.</param>
/// <param name="Details">What the check found, in a sentence that the report shows.</param>
internal sealed record CheckOutcome(string Name, bool Passed, string Details);
