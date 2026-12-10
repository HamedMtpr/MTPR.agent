using System.Globalization;
using MTPR.Agent.Evaluation.Providers;
using MTPR.Agent.Evaluation.Results;
using MTPR.Agent.Evaluation.Scenarios;

namespace MTPR.Agent.Evaluation.Running;

/// <summary>
/// Runs scenarios one after the other with one source of answers, each run in a directory of its own.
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
    /// <param name="outputDirectory">The directory that receives one directory for every run.</param>
    /// <param name="repeat">How often every scenario runs.</param>
    /// <param name="label">The label that the runs share.</param>
    /// <param name="cancellationToken">Stops the evaluation.</param>
    /// <returns>The results in the order of the runs.</returns>
    /// <exception cref="EvaluationException">A run cannot start.</exception>
    public async Task<IReadOnlyList<RunResult>> RunAsync(
        IReadOnlyList<Scenario> scenarios,
        string? sharedSettings,
        string outputDirectory,
        int repeat,
        string? label,
        CancellationToken cancellationToken)
    {
        List<RunResult> results = [];

        foreach (var scenario in scenarios)
        {
            for (var number = 1; number <= repeat; number++)
            {
                var run = repeat == 1 ? scenario.Name : string.Create(CultureInfo.InvariantCulture, $"{scenario.Name}-{number}");
                RunLayout layout = new(Path.Combine(outputDirectory, run));

                // The directory is looked at before the source of the answers starts a run that would then have no result.
                layout.EnsureUnused();

                var model = await source.BeginAsync(run, scenario.Name, cancellationToken);

                results.Add(await runner.RunAsync(new(scenario, sharedSettings, run, layout, label, source.Description), model, cancellationToken));
                await source.EndAsync(run, layout, cancellationToken);
            }
        }

        return results;
    }
}
