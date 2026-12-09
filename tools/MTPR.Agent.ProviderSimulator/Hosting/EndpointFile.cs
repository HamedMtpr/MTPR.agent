namespace MTPR.Agent.ProviderSimulator.Hosting;

/// <summary>
/// The file next to the database in which a running simulator writes its address, so that its commands find it without being told the port.
/// </summary>
internal static class EndpointFile
{
    /// <returns>The path of the endpoint file of a database.</returns>
    public static string PathFor(string databasePath) => Path.GetFullPath(databasePath) + ".endpoint";

    /// <summary>
    /// Writes the address of the simulator that serves the database.
    /// </summary>
    public static void Write(string path, Uri address) => File.WriteAllText(path, address.ToString());

    /// <returns>The address in the file, or <see langword="null"/> when there is no file or no address in it.</returns>
    public static Uri? Read(string path) =>
        File.Exists(path) && Uri.TryCreate(File.ReadAllText(path).Trim(), UriKind.Absolute, out var address) ? address : null;

    /// <summary>
    /// Removes the file of a simulator that stops.
    /// </summary>
    public static void Delete(string path) => File.Delete(path);
}
