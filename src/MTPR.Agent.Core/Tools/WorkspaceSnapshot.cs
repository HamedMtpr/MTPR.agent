using MTPR.Agent.Core.Models.Repositories;
using MTPR.Agent.Core.Paths;

namespace MTPR.Agent.Core.Tools;

/// <summary>
/// The content of every file of a workspace at one moment, by which the changes of a command are found.
/// </summary>
internal sealed class WorkspaceSnapshot(Dictionary<string, string> snapshotFiles)
{
    // An editor keeps its own state in the workspace, writes it whenever it likes and holds some of its files for itself.
    // Nothing in it is a change of a task, and a file that cannot be read would make every change of the workspace an unknown one.
    private static readonly HashSet<string> editorDirectories = new(StringComparer.OrdinalIgnoreCase) { ".vs", ".idea" };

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
                    var name = Path.GetFileName(path);

                    if (directory == root && name == ".git")
                    {
                        continue;
                    }

                    var attributes = File.GetAttributes(path);
                    if ((attributes & FileAttributes.ReparsePoint) != 0)
                    {
                        return null;
                    }

                    if ((attributes & FileAttributes.Directory) == 0)
                    {
                        files.Add(RepositoryPath.ToRelative(root, path), ContentIdentity.HashOf(path));
                    }
                    else if (!editorDirectories.Contains(name))
                    {
                        directories.Push(path);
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

    /// <returns>What identifies the content that a file had at this moment.</returns>
    public string IdentityOf(string path) => files.GetValueOrDefault(path, ContentIdentity.Missing);

    /// <returns>What happened to a file that differs between the two moments.</returns>
    public FileChangeType ChangeTypeOf(string path, WorkspaceSnapshot after)
    {
        if (!files.ContainsKey(path))
        {
            return FileChangeType.Added;
        }

        return after.files.ContainsKey(path) ? FileChangeType.Modified : FileChangeType.Deleted;
    }
}
