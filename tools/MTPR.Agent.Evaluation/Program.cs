using System.Text;
using MTPR.Agent.Evaluation.CommandLine;
using MTPR.Agent.ProviderSimulator.CommandLine;

namespace MTPR.Agent.Evaluation;

/// <summary>
/// The entry point of the evaluation runner.
/// </summary>
internal static class Program
{
    /// <summary>
    /// Runs one command of the evaluation.
    /// </summary>
    /// <param name="arguments">The command and its options.</param>
    /// <returns>The exit code of the process.</returns>
    public static async Task<int> Main(string[] arguments)
    {
        // The texts of a run are written as UTF-8, whatever the code page of the console is.
        UTF8Encoding encoding = new(encoderShouldEmitUTF8Identifier: false);

        using StopSignal stop = new();
        await using StreamWriter output = new(Console.OpenStandardOutput(), encoding) { AutoFlush = true };
        await using StreamWriter error = new(Console.OpenStandardError(), encoding) { AutoFlush = true };

        return await EvaluationCommandLine.RunAsync(arguments, output, error, stop.Token);
    }
}
