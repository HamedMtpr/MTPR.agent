using System.Text;
using MTPR.Agent.Cli.CommandLine;

namespace MTPR.Agent.Cli;

/// <summary>
/// The entry point of the console client.
/// </summary>
internal static class Program
{
    /// <summary>
    /// Runs a command of the console client.
    /// </summary>
    /// <param name="arguments">The command and its options.</param>
    /// <returns>The exit code of the process.</returns>
    public static async Task<int> Main(string[] arguments)
    {
        // The events of a run hold text in any language, so the console writes UTF-8 whatever its code page is.
        UTF8Encoding encoding = new(encoderShouldEmitUTF8Identifier: false);

        using StopSignal stop = new();
        await using StreamWriter output = new(Console.OpenStandardOutput(), encoding) { AutoFlush = true };
        await using StreamWriter error = new(Console.OpenStandardError(), encoding) { AutoFlush = true };

        return await CliCommandLine.RunAsync(arguments, Console.In, output, error, CliEnvironment.OfProcess(), stop.Token);
    }
}
