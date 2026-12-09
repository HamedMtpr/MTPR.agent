using System.Text;
using MTPR.Agent.ProviderSimulator.CommandLine;

namespace MTPR.Agent.ProviderSimulator;

/// <summary>
/// The entry point of the provider simulator.
/// </summary>
internal static class Program
{
    /// <summary>
    /// Runs one command of the simulator.
    /// </summary>
    /// <param name="arguments">The command and its options.</param>
    /// <returns>The exit code of the process.</returns>
    public static async Task<int> Main(string[] arguments)
    {
        // The texts of a conversation are written and read as UTF-8, whatever the code page of the console is.
        UTF8Encoding encoding = new(encoderShouldEmitUTF8Identifier: false);

        using StopSignal stop = new();
        await using StreamWriter output = new(Console.OpenStandardOutput(), encoding) { AutoFlush = true };
        await using StreamWriter error = new(Console.OpenStandardError(), encoding) { AutoFlush = true };
        using StreamReader input = new(Console.OpenStandardInput(), encoding);

        return await SimulatorCommandLine.RunAsync(arguments, output, error, input, stop.Token);
    }
}
