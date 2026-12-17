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
    public static ServiceHandshake? Read(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        return File.Exists(path) ? ServiceHandshake.Parse(File.ReadAllText(path)) : null;
    }

    /// <summary>
    /// Removes the file of a service that stops, when it still holds the handshake of that service. A service that started later
    /// may have written its own handshake into the file, and that one stays. A file that is not there is no failure.
    /// </summary>
    /// <param name="path">The file.</param>
    /// <param name="handshake">The handshake of the service that stops.</param>
    public static void Delete(string path, ServiceHandshake handshake)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentNullException.ThrowIfNull(handshake);

        ServiceHandshake? found;

        try
        {
            found = Read(path);
        }
        catch (FormatException)
        {
            return;
        }

        if (found == handshake)
        {
            File.Delete(path);
        }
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
