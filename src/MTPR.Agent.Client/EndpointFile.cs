using System.Diagnostics.CodeAnalysis;

namespace MTPR.Agent.Client;

/// <summary>
/// The file in which a service leaves its handshake, so that a client that did not start it can reach it, also after a restart of the client.
/// Only the user of the service can read the file: on Linux and macOS it is made readable by its owner alone, and on Windows
/// it lies in the profile of the user, whose directories other users cannot read.
/// </summary>
public static class EndpointFile
{
    /// <summary>
    /// Gets where a service leaves its handshake when nothing else is said: in the application data of the user.
    /// </summary>
    public static string DefaultPath { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.DoNotVerify),
        "MTPR.Agent",
        "Service",
        "endpoint.json");

    /// <summary>
    /// Writes a handshake. The file is made private before the secret is written into it.
    /// </summary>
    /// <param name="path">The file.</param>
    /// <param name="handshake">The handshake.</param>
    public static void Write(string path, ServiceHandshake handshake)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentNullException.ThrowIfNull(handshake);

        var full = Path.GetFullPath(path);

        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        File.WriteAllText(full, string.Empty);
        restrictToOwner(full);
        File.WriteAllText(full, handshake.ToJson());
    }

    /// <summary>
    /// Reads a handshake.
    /// </summary>
    /// <param name="path">The file.</param>
    /// <returns>The handshake, or <see langword="null"/> when there is no file.</returns>
    /// <exception cref="FormatException">The file holds no handshake of this version of the protocol.</exception>
    /// <exception cref="IOException">Another program does not let the file be read.</exception>
    /// <exception cref="UnauthorizedAccessException">The user may not read the file.</exception>
    public static ServiceHandshake? Read(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        string text;

        try
        {
            // A service can write or remove the file at the same moment, and a client that reads it does not keep the service from doing so.
            using FileStream file = new(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using StreamReader reader = new(file);

            text = reader.ReadToEnd();
        }
        catch (FileNotFoundException)
        {
            return null;
        }
        catch (DirectoryNotFoundException)
        {
            return null;
        }

        return ServiceHandshake.Parse(text);
    }

    /// <summary>
    /// Removes the file of a service that stops, when it still holds the handshake of that service. A service that started later
    /// may have written its own handshake into the file, and that one stays. A file that is not there is no failure, and neither is a file
    /// that cannot be removed now: nobody answers at its address any more, so whoever reads it finds no service.
    /// </summary>
    /// <param name="path">The file.</param>
    /// <param name="handshake">The handshake of the service that stops.</param>
    public static void Delete(string path, ServiceHandshake handshake)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentNullException.ThrowIfNull(handshake);

        try
        {
            if (Read(path) == handshake)
            {
                File.Delete(path);
            }
        }
        catch (Exception exception) when (exception is FormatException or IOException or UnauthorizedAccessException)
        {
            // The file holds no handshake, or it cannot be read or removed. A service that stops does not fail for it.
        }
    }

    /// <summary>
    /// Takes the turn of a client that uses a running service and starts one when none runs. The client takes it before it reads the file,
    /// and gives it back when the service that it started has left its handshake. Without turns, two clients that look at the same moment
    /// would both find no service and both start one. The turn is a file next to the endpoint file, with <c>.lock</c> after its name.
    /// </summary>
    /// <param name="path">The endpoint file.</param>
    /// <param name="patience">How long to wait for another client, which can be starting a service.</param>
    /// <param name="cancellationToken">Cancels the wait.</param>
    /// <returns>The turn, which the client disposes to give it back.</returns>
    /// <exception cref="TimeoutException">Another client still had the turn after that time.</exception>
    /// <exception cref="IOException">The file of the turn cannot be created.</exception>
    /// <exception cref="UnauthorizedAccessException">The user may not write the file of the turn.</exception>
    public static Task<FileLock> TakeTurnAsync(string path, TimeSpan patience, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        return FileLock.TakeAsync(path + ".lock", patience, cancellationToken);
    }

    // One branch runs on Windows and the other on Linux and macOS, so no single system runs both; the tests of each system check its own.
    [ExcludeFromCodeCoverage(Justification = "The branches of this method depend on the operating system that runs it.")]
    private static void restrictToOwner(string path)
    {
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite);
        }
    }
}
