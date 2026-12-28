namespace Mtpr.TestUtilities;

/// <summary>
/// The directories that tests work in.
/// </summary>
public static class TestDirectory
{
    private const int attempts = 50;

    private static readonly TimeSpan pause = TimeSpan.FromMilliseconds(100);

    /// <summary>
    /// Creates two directories, <c>Project</c> and <c>project</c>, whose paths differ in nothing but the case of a letter. Where the file system
    /// takes both names for one directory, the test that asks for them is skipped.
    /// </summary>
    /// <remarks>
    /// The file system is asked, and not the operating system: Linux tells such names apart, macOS does so on some drives,
    /// and Windows in the directories in which somebody turned it on, which is what this does for the directory of the two.
    /// </remarks>
    /// <param name="parent">The directory that the two get; it does not exist yet.</param>
    /// <param name="cancellationToken">Ends the waiting for the directories.</param>
    /// <returns>The full paths of the two directories.</returns>
    public static async Task<(string Upper, string Lower)> CreateTwinsAsync(string parent, CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(parent);

        if (OperatingSystem.IsWindows())
        {
            // A drive that cannot do this refuses it, and then the second name finds the first directory below.
            await SystemProgram.RunAsync("fsutil.exe", ["file", "setCaseSensitiveInfo", parent, "enable"], cancellationToken);
        }

        var upper = Directory.CreateDirectory(Path.Combine(parent, "Project")).FullName;
        var lower = Path.Combine(parent, "project");

        Assert.SkipWhen(Directory.Exists(lower), "The file system of the temporary directory takes two names that differ only in their case for one.");
        Directory.CreateDirectory(lower);

        return (upper, lower);
    }

    /// <summary>
    /// Gets the path of a directory on the share that Windows keeps for each drive, so that a test meets a directory of the network without
    /// a second machine. Where the user may not open that share, and on the other systems, the test that asks for it is skipped.
    /// </summary>
    /// <param name="path">The full path of a directory on a drive of this machine.</param>
    /// <returns>The full path of the same directory on the share.</returns>
    public static string OnShare(string path)
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Only Windows keeps a share for each drive.");

        var shared = @"\\localhost\" + path.Replace(':', '$');

        Assert.SkipUnless(Directory.Exists(shared), $"The user may not open '{shared}', which is a share for administrators.");

        return shared;
    }

    /// <summary>
    /// Removes a directory of a test with everything in it.
    /// </summary>
    /// <remarks>
    /// On Windows a directory can stay in use for a moment after the process that worked in it has ended: the console host
    /// of the process lets go of it a little later, and so does a scanner that looks at what the process left. A test that
    /// stopped a command would then fail for a reason that has nothing to do with what it tests, so the removal is tried again
    /// for a few seconds before it fails.
    /// </remarks>
    /// <param name="path">The directory to remove.</param>
    public static void Delete(string path)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                Directory.Delete(path, recursive: true);

                return;
            }
            catch (Exception exception) when (attempt < attempts && exception is (IOException and not DirectoryNotFoundException) or UnauthorizedAccessException)
            {
                Thread.Sleep(pause);
            }
        }
    }
}
