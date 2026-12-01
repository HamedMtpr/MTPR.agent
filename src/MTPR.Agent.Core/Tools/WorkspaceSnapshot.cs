using System.Security.Cryptography;
using MTPR.Agent.Core.Paths;

namespace MTPR.Agent.Core.Tools;

internal sealed class WorkspaceSnapshot(Dictionary<string, string> snapshotFiles)
{
    private readonly Dictionary<string, string> files = snapshotFiles;

    public static WorkspaceSnapshot? Capture(string root)
    {
        try
        {
            Dictionary<string, string> files = new(StringComparer.Ordinal);
            var directories = new Stack<string>();
            directories.Push(root);

            while (directories.TryPop(out var directory))
            {
                foreach (var path in Directory.EnumerateFileSystemEntries(directory))
                {
                    if (directory == root && Path.GetFileName(path) == ".git")
                    {
                        continue;
                    }

                    var attributes = File.GetAttributes(path);
                    if ((attributes & FileAttributes.ReparsePoint) != 0)
                    {
                        return null;
                    }

                    if ((attributes & FileAttributes.Directory) != 0)
                    {
                        directories.Push(path);
                    }
                    else
                    {
                        using var stream = File.OpenRead(path);
                        files.Add(RepositoryPath.ToRelative(root, path), Convert.ToHexString(SHA256.HashData(stream)));
                    }
                }
            }

            return new(files);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    public IEnumerable<string> FindChanges(WorkspaceSnapshot after) =>
        files.Keys.Union(after.files.Keys, StringComparer.Ordinal).
            Where(path => !files.TryGetValue(path, out var hash)
                || !after.files.TryGetValue(path, out var newHash)
                || hash != newHash);
}
