namespace MTPR.Agent.Cli.CommandLine;

/// <summary>
/// What the console client takes from the process that it runs in. A test gives the client an environment of its own.
/// </summary>
/// <param name="CurrentDirectory">The directory that relative paths start from, and the workspace when none is named.</param>
/// <param name="EndpointFile">The file in which the service left its handshake, when no other file is named.</param>
internal sealed record CliEnvironment(string CurrentDirectory, string EndpointFile)
{
    /// <returns>The environment of this process.</returns>
    public static CliEnvironment OfProcess() => new(Environment.CurrentDirectory, Client.EndpointFile.DefaultPath);
}
