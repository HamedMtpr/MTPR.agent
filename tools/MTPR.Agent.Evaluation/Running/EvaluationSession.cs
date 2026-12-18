using System.Globalization;
using MTPR.Agent.Evaluation.Providers;
using MTPR.Agent.Evaluation.Results;
using MTPR.Agent.Evaluation.Scenarios;

namespace MTPR.Agent.Evaluation.Running;

/// <summary>
/// Runs scenarios one after the other with one source of answers, each run in a directory of its own.
/// A run that a recording answers is named after its scenario. Any other run is numbered, so that nothing that a model reads names the scenario.
/// </summary>
/// <param name="runner">Runs one scenario.</param>
/// <param name="source">Where the answers of the runs come from.</param>
internal sealed class EvaluationSession(ScenarioRunner runner, IModelSource source)
{
    /// <summary>
    /// Runs the scenarios.
    /// </summary>
    /// <param name="scenarios">The scenarios to run, in their order.</param>
    /// <param name="sharedSettings">The configuration file that all scenarios share; <see langword="null"/> when there is none.</param>
    /// <param name="commandSettings">The configuration file that the command adds to every run; <see langword="null"/> when it adds none.</param>
    /// <param name="outputDirectory">The directory that receives one directory for every run.</param>
    /// <param name="repeat">How often every scenario runs.</param>
    /// <param name="label">The label that the runs share.</param>
    /// <param name="cancellationToken">Stops the evaluation.</param>
    /// <returns>The results in the order of the runs.</returns>
    /// <exception cref="EvaluationException">A run cannot start.</exception>
    public async Task<IReadOnlyList<RunResult>> RunAsync(
        IReadOnlyList<Scenario> scenarios,
        string? sharedSettings,
        string? commandSettings,
        string outputDirectory,
        int repeat,
        string? label,
        CancellationToken cancellationToken)
    {
        List<RunResult> results = [];

        // The name of a run is part of every path that the agent works with, and a responder sees it with every request.
        // Where a model reads these, the name must not say what the scenario is about to show, so the runs are numbered.
        // A recording answers whatever it is asked, and its runs keep the names of their scenarios.
        var numbered = source.Description.Answers != ModelDescription.Recording;

        foreach (var scenario in scenarios)
        {
            for (var number = 1; number <= repeat; number++)
            {
                var run = numbered
                    ? freeNumberIn(outputDirectory)
                    : repeat == 1 ? scenario.Name : string.Create(CultureInfo.InvariantCulture, $"{scenario.Name}-{number}");
                RunLayout layout = new(Path.Combine(outputDirectory, run));

                // The directory is looked at before the source of the answers starts a run that would then have no result.
                layout.EnsureUnused();

                var (model, toolCalls) = await source.BeginAsync(run, scenario.Name, cancellationToken);

                results.Add(await runner.RunAsync(
                    new(scenario, sharedSettings, commandSettings, run, layout, label, source.Description, toolCalls),
                    model,
                    cancellationToken));
                await source.EndAsync(run, layout, cancellationToken);
            }
        }

        return results;
    }

    // Several commands add runs to one directory, so a run takes the first number that no run of the directory has.
    private static string freeNumberIn(string outputDirectory)
    {
        var number = 1;

        while (Directory.Exists(Path.Combine(outputDirectory, nameOf(number))))
        {
            number++;
        }

        return nameOf(number);
    }

    private static string nameOf(int number) => string.Create(CultureInfo.InvariantCulture, $"run-{number}");
}
