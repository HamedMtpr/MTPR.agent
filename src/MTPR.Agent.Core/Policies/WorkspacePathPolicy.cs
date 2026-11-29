using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Exceptions;

namespace MTPR.Agent.Core.Policies;

/// <summary>
/// Allows access only to paths inside a workspace root directory.
/// </summary>
/// <param name="root">The workspace root directory.</param>
public sealed class WorkspacePathPolicy(string root) : IPathPolicy
{
    private readonly string rootPath = resolveRoot(root);

    /// <inheritdoc />
    public string Resolve(string path)
    {
        ArgumentNullException.ThrowIfNull(path);

        var full = Path.GetFullPath(Path.Combine(rootPath, path));

        if (!isInsideRoot(full))
        {
            throw new PolicyViolationException($"Path '{path}' is outside the workspace.");
        }

        return full;
    }

    private static string resolveRoot(string root)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(root);

        return Path.GetFullPath(root);
    }

    private bool isInsideRoot(string fullPath)
    {
        var relative = Path.GetRelativePath(rootPath, fullPath);

        return relative != ".."
            && !relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal)
            && !Path.IsPathRooted(relative);
    }
}
