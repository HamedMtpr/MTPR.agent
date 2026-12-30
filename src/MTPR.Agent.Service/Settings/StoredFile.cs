using Microsoft.AspNetCore.Http;
using MTPR.Agent.Service.Protocol;

namespace MTPR.Agent.Service.Settings;

/// <summary>
/// Replaces a file in the data directory that keeps what the clients of the service chose. The new file is written beside the one before
/// and takes its place only when it is complete, so a disk that is full, or a service that ends meanwhile, does not take the choice before away.
/// </summary>
internal static class StoredFile
{
    /// <summary>
    /// Replaces a file.
    /// </summary>
    /// <param name="file">The file. It need not exist.</param>
    /// <param name="content">The new content.</param>
    /// <exception cref="ProtocolException">The file cannot be written. It is what it was before.</exception>
    public static void Replace(string file, string content) => Replace<object?>(file, content, _ => null);

    /// <summary>
    /// Replaces a file after somebody looked at the new one.
    /// </summary>
    /// <param name="file">The file. It need not exist.</param>
    /// <param name="content">The new content.</param>
    /// <param name="check">Reads the new file, whose path it gets, and throws when it must not take the place of the one before.</param>
    /// <returns>What the check returned.</returns>
    /// <exception cref="ProtocolException">The file cannot be written. It is what it was before.</exception>
    public static T Replace<T>(string file, string content, Func<string, T> check)
    {
        var proposed = file + ".proposed";

        try
        {
            File.WriteAllText(proposed, content);

            var found = check(proposed);

            File.Move(proposed, file, overwrite: true);

            return found;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // A client reads from the status that nothing is changed, and its user reads what to repair.
            throw new ProtocolException(StatusCodes.Status400BadRequest, $"The agent service cannot write '{file}'. {exception.Message}");
        }
    }
}
