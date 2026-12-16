using MTPR.Agent.Hosting;

namespace MTPR.Agent.Evaluation.Running;

/// <summary>
/// The settings of a run: the files that the runner wrote next to the workspace, and the environment of the host.
/// The session reads them when each of its runs starts, so a file that is added before the continuation of a task takes effect then.
/// </summary>
/// <param name="files">The configuration files, the most general one first.</param>
/// <param name="environment">The environment variables of the host.</param>
internal sealed class RunSettings(List<string> files, IReadOnlyDictionary<string, string> environment) : ISessionSettings
{
    /// <summary>
    /// Gets the configuration files, to which the runner adds.
    /// </summary>
    public List<string> Files { get; } = files;

    /// <inheritdoc />
    IReadOnlyList<string> ISessionSettings.Files => Files;

    /// <inheritdoc />
    public IReadOnlyDictionary<string, string> Environment { get; } = environment;
}
