using System.Collections;

namespace MTPR.Agent.Evaluation.CommandLine;

/// <summary>
/// What a command takes from the process that it runs in. A test gives a command an environment of its own.
/// </summary>
/// <param name="CurrentDirectory">The directory that relative paths start from, and that the search for the scenarios starts in.</param>
/// <param name="DataDirectory">The directory that receives the runs when none is named: it lies outside of every repository.</param>
/// <param name="Variables">The environment variables: they set single settings of the agent, and they hold the key of a provider.</param>
/// <param name="TimeProvider">The clock.</param>
internal sealed record EvaluationEnvironment(
    string CurrentDirectory,
    string DataDirectory,
    IReadOnlyDictionary<string, string> Variables,
    TimeProvider TimeProvider)
{
    /// <returns>The environment of this process.</returns>
    public static EvaluationEnvironment OfProcess() =>
        new(
            Environment.CurrentDirectory,

            // The path of a workspace reaches the model with what the tools return, so the directory is not named after the evaluation.
            Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.DoNotVerify),
                "MTPR.Agent",
                "Runs"),
            Environment.GetEnvironmentVariables().Cast<DictionaryEntry>().ToDictionary(entry => (string)entry.Key, entry => (string)entry.Value!),
            TimeProvider.System);
}
