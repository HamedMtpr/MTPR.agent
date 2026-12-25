namespace MTPR.Agent.Core.Runners;

/// <summary>
/// The settings that the agent gives to every command of Git. Git starts programs that the configuration and the hooks of a repository name,
/// and the agent asks nobody before it reads the state of a repository. With these settings that starts nothing which the agent could have
/// written into its workspace as a file: neither the inside of a repository nor a hook.
/// </summary>
internal static class GitSettings
{
    // The root of a workspace that is no repository of its own can hold files that look like the inside of a repository, with a
    // configuration that names programs. Git takes them for a repository only when a command names it as one.
    private static readonly string[] always = ["-c", "safe.bareRepository=explicit"];

    // These two write down what they learned about the files, and Git runs a hook after that. The directory of the hooks can be one of
    // the working tree.
    private static readonly string[] withoutHooks = [.. always, "-c", "core.hooksPath=/dev/null"];

    /// <param name="fileName">The program of the command.</param>
    /// <param name="arguments">The arguments of the command.</param>
    /// <returns>The arguments that come before those of the command. For another program than Git there are none.</returns>
    public static IReadOnlyList<string> For(string fileName, IReadOnlyList<string> arguments)
    {
        if (!Path.GetFileNameWithoutExtension(fileName).Equals("git", StringComparison.OrdinalIgnoreCase))
        {
            return [];
        }

        // The operation is the first argument that neither names nor is a setting.
        var operation = arguments
            .Where((argument, index) => argument != "-c" && arguments.ElementAtOrDefault(index - 1) != "-c")
            .FirstOrDefault();

        return operation is "status" or "diff" ? withoutHooks : always;
    }
}
