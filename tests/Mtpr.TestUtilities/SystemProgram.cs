using System.Diagnostics;

namespace Mtpr.TestUtilities;

/// <summary>
/// Runs a program of the operating system for a test that needs something of the file system that .NET has no call for.
/// </summary>
internal static class SystemProgram
{
    /// <returns>The exit code of the program, and what it wrote.</returns>
    public static async Task<(int ExitCode, string Output)> RunAsync(string program, IEnumerable<string> arguments, CancellationToken cancellationToken)
    {
        ProcessStartInfo start = new(program, arguments)
        {
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };

        using var process = Process.Start(start)!;
        var output = process.StandardOutput.ReadToEndAsync(cancellationToken);
        var error = process.StandardError.ReadToEndAsync(cancellationToken);

        await process.WaitForExitAsync(cancellationToken);

        return (process.ExitCode, await output + await error);
    }
}
