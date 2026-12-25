using MTPR.Agent.Core.Runners;

namespace MTPR.Agent.Core.Tests.TestDoubles;

/// <summary>
/// Creates a link to a directory the way a user without special rights can: a junction on Windows and a symbolic link elsewhere.
/// </summary>
internal static class DirectoryLink
{
    public static async Task CreateAsync(string link, string target, CancellationToken cancellationToken)
    {
        if (OperatingSystem.IsWindows())
        {
            var junction = await new ProcessCommandRunner().RunAsync(
                "cmd.exe",
                ["/c", "mklink", "/J", link, target],
                Path.GetDirectoryName(link)!,
                cancellationToken);

            junction.ExitCode.Should().Be(0, junction.Output);
        }
        else
        {
            Directory.CreateSymbolicLink(link, target);
        }
    }

    /// <summary>
    /// Removes a link and leaves what it names. A link that leads nowhere is removed as well.
    /// </summary>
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
