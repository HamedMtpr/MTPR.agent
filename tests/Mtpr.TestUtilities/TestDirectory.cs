namespace Mtpr.TestUtilities;

/// <summary>
/// The directories that tests work in.
/// </summary>
public static class TestDirectory
{
    private const int attempts = 50;

    private static readonly TimeSpan pause = TimeSpan.FromMilliseconds(100);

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
