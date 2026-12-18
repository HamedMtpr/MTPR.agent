using MTPR.Agent.Evaluation.Results;
using MTPR.Agent.Evaluation.Scenarios;

namespace MTPR.Agent.Evaluation.Running;

/// <summary>
/// One run of a scenario that is about to start.
/// </summary>
/// <param name="Scenario">The scenario.</param>
/// <param name="SharedSettings">The configuration file that all scenarios share; <see langword="null"/> when there is none.</param>
/// <param name="CommandSettings">The configuration file that the command adds to every run, such as the prices and the limits of a run
/// against a service; <see langword="null"/> when it adds none.</param>
/// <param name="Run">The name of the run.</param>
/// <param name="Layout">The directories of the run.</param>
/// <param name="Label">The label that the runs of one evaluation share.</param>
/// <param name="Model">Where the answers of the run come from.</param>
/// <param name="ToolCalls">The form of the tool calls that the answers need, such as the form of a recording; <see langword="null"/> for the form of the settings.</param>
internal sealed record RunRequest(
    Scenario Scenario,
    string? SharedSettings,
    string? CommandSettings,
    string Run,
    RunLayout Layout,
    string? Label,
    ModelDescription Model,
    string? ToolCalls = null)
{
    /// <summary>
    /// Gets the name under which the run is shown to whoever watches it. A run with a number is shown with its scenario,
    /// because the number alone says nothing to a person.
    /// </summary>
    public string Display => Run.StartsWith(Scenario.Name, StringComparison.Ordinal) ? Run : $"{Run}, {Scenario.Name}";
}
