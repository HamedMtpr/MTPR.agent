namespace Mtpr.TestUtilities;

/// <summary>
/// Creates a link to a directory the way a user without special rights can: a junction on Windows and a symbolic link elsewhere.
/// </summary>
public static class DirectoryLink
{
    /// <summary>
    /// Creates a link to a directory.
    /// </summary>
    /// <param name="link">The full path of the link.</param>
    /// <param name="target">The full path of the directory.</param>
    /// <param name="cancellationToken">Ends the waiting for the link.</param>
    /// <returns>A task that completes when the link exists.</returns>
    public static async Task CreateAsync(string link, string target, CancellationToken cancellationToken)
    {
        if (OperatingSystem.IsWindows())
        {
            var (exitCode, output) = await SystemProgram.RunAsync("cmd.exe", ["/c", "mklink", "/J", link, target], cancellationToken);

            exitCode.Should().Be(0, output);
        }
        else
        {
            Directory.CreateSymbolicLink(link, target);
        }
    }

    /// <summary>
    /// Removes a link and leaves what it names. A link that leads nowhere is removed as well.
    /// </summary>
    /// <param name="link">The full path of the link.</param>
    public static void Delete(string link)
    {
        // A junction is a directory of its own kind, and a symbolic link is an entry of its directory like a file.
        if (OperatingSystem.IsWindows())
        {
            Directory.Delete(link);
        }
        else
        {
            File.Delete(link);
        }
    }
}
