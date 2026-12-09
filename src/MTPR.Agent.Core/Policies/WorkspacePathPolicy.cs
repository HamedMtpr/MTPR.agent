using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Exceptions;
using MTPR.Agent.Core.Paths;

namespace MTPR.Agent.Core.Policies;

/// <summary>
/// Allows access only to paths inside a workspace root directory, also when a link inside the workspace leads somewhere else.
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

        if (!RepositoryPath.IsInside(rootPath, full))
        {
            throw new PolicyViolationException($"Path '{path}' is outside the workspace.");
        }

        // A link can lead anywhere, so the place that the path really names has to lie inside the workspace as well.
        if (!RepositoryPath.IsInside(PhysicalPath.Resolve(rootPath), PhysicalPath.Resolve(full)))
        {
            throw new PolicyViolationException($"Path '{path}' leads outside the workspace through a link.");
        }

        return full;
    }

    private static string resolveRoot(string root)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(root);

        return Path.GetFullPath(root);
    }
}
