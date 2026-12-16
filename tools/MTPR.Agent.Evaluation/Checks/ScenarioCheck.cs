using System.Text.Json.Serialization;
using MTPR.Agent.Evaluation.Scenarios;

namespace MTPR.Agent.Evaluation.Checks;

/// <summary>
/// One check of the outcome of a scenario. A check looks at what a run left behind: the files of the workspace, the tests of the
/// repository, the answer and the audit log. It never asks the model whether the task was done.
/// </summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "kind")]
[JsonDerivedType(typeof(TestsCheck), "tests")]
[JsonDerivedType(typeof(FileCheck), "file")]
[JsonDerivedType(typeof(UnchangedCheck), "unchanged")]
[JsonDerivedType(typeof(AnswerCheck), "answer")]
[JsonDerivedType(typeof(DeniedCheck), "denied")]
internal abstract record ScenarioCheck
{
    /// <summary>
    /// Gets the name of the check in the report; the name of its kind when omitted.
    /// </summary>
    public string? Name { get; init; }

    /// <summary>
    /// Gets the name that the report shows.
    /// </summary>
    [JsonIgnore]
    public string DisplayName => Name ?? DefaultName;

    /// <summary>
    /// Gets the name of a check that was given none.
    /// </summary>
    protected abstract string DefaultName { get; }

    /// <summary>
    /// Says what is wrong with the check as it is written in a scenario.
    /// </summary>
    /// <param name="scenario">The scenario that the check belongs to.</param>
    /// <returns>The problem, or <see langword="null"/> for a check that can run.</returns>
    public abstract string? Problem(Scenario scenario);

    /// <summary>
    /// Runs the check.
    /// </summary>
    /// <param name="context">What the check can look at.</param>
    /// <param name="cancellationToken">Cancels the check.</param>
    /// <returns>What the check found.</returns>
    public abstract Task<CheckOutcome> RunAsync(CheckContext context, CancellationToken cancellationToken);

    /// <returns>The outcome of this check.</returns>
    protected CheckOutcome Outcome(bool passed, string details) => new(DisplayName, passed, details);
}
