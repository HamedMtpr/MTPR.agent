using System.Collections;
using MTPR.Agent.Client;

namespace MTPR.Agent.Service.CommandLine;

/// <summary>
/// What the service takes from the process that it runs in. A test gives the service an environment of its own.
/// </summary>
/// <param name="CurrentDirectory">The directory that relative paths of the options start from.</param>
/// <param name="DataDirectory">The directory of the service when none is named: the settings that clients change, and the audit logs.</param>
/// <param name="EndpointFile">The file in which the service leaves its handshake when none is named.</param>
/// <param name="Variables">The environment variables: they set single settings of the agent, and they hold the key of the provider.</param>
/// <param name="TimeProvider">The clock.</param>
internal sealed record ServiceEnvironment(
    string CurrentDirectory,
    string DataDirectory,
    string EndpointFile,
    IReadOnlyDictionary<string, string> Variables,
    TimeProvider TimeProvider)
{
    /// <returns>The environment of this process.</returns>
    public static ServiceEnvironment OfProcess() =>
        new(
            Environment.CurrentDirectory,
            Path.GetDirectoryName(Client.EndpointFile.DefaultPath)!,
            Client.EndpointFile.DefaultPath,
            Environment.GetEnvironmentVariables().Cast<DictionaryEntry>().ToDictionary(entry => (string)entry.Key, entry => (string)entry.Value!),
            TimeProvider.System);
}
