namespace MTPR.Agent.Evaluation.Running;

/// <summary>
/// Copies directories.
/// </summary>
internal static class FileTree
{
    /// <summary>
    /// Copies the files of a directory and of the directories below it. A file that exists at the destination is replaced.
    /// </summary>
    /// <param name="source">The directory to copy.</param>
    /// <param name="destination">The directory that receives the copy; it is created when it does not exist.</param>
    /// <param name="skippedDirectories">The names of the directories that are not copied, wherever they lie.</param>
    public static void Copy(string source, string destination, IReadOnlyCollection<string> skippedDirectories)
    {
        Directory.CreateDirectory(destination);

        foreach (var file in Directory.EnumerateFiles(source))
        {
            File.Copy(file, Path.Combine(destination, Path.GetFileName(file)), overwrite: true);
        }

        foreach (var directory in Directory.EnumerateDirectories(source))
        {
            var name = Path.GetFileName(directory);

            if (!skippedDirectories.Contains(name))
            {
                Copy(directory, Path.Combine(destination, name), skippedDirectories);
            }
        }
    }
}
