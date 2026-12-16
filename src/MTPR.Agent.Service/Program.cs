using System.Text;
using MTPR.Agent.Service.CommandLine;

namespace MTPR.Agent.Service;

/// <summary>
/// The entry point of the agent service.
/// </summary>
internal static class Program
{
    /// <summary>
    /// Runs the service until a client stops it or the process is asked to stop.
    /// </summary>
    /// <param name="arguments">The options of the service.</param>
    /// <returns>The exit code of the process.</returns>
    public static async Task<int> Main(string[] arguments)
    {
        // The handshake and the messages are written as UTF-8, whatever the code page of the console is.
        UTF8Encoding encoding = new(encoderShouldEmitUTF8Identifier: false);

        using StopSignal stop = new();
        await using StreamWriter output = new(Console.OpenStandardOutput(), encoding) { AutoFlush = true };
        await using StreamWriter error = new(Console.OpenStandardError(), encoding) { AutoFlush = true };

        return await ServiceCommandLine.RunAsync(arguments, output, error, ServiceEnvironment.OfProcess(), stop.Token);
    }
}
