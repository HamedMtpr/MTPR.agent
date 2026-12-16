using System.Text.Json;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Hosting.Tests;

/// <summary>
/// A test with a workspace, and with a place for settings, audit logs and checkpoints outside of it, all of which it deletes at its end.
/// </summary>
public abstract class HostingTest : IntegrationTest, IDisposable
{
    protected HostingTest()
    {
        Root = Path.Combine(Path.GetTempPath(), "mtpr-hosting-" + Guid.NewGuid().ToString("N"));
        Workspace = Path.Combine(Root, "workspace");
        Directory.CreateDirectory(Workspace);
        File.WriteAllText(Path.Combine(Workspace, "README.md"), "# Sample\nThe sample greets people.\n");
    }

    protected string Root { get; }

    protected string Workspace { get; }

    protected string AuditDirectory => Path.Combine(Root, "audit");

    protected string Checkpoints => Path.Combine(Root, "checkpoints");

    protected static CancellationToken Token => TestContext.Current.CancellationToken;

    public void Dispose()
    {
        TestDirectory.Delete(Root);
        GC.SuppressFinalize(this);
    }

    /// <summary>
    /// Writes a configuration file outside of the workspace.
    /// </summary>
    /// <param name="json">The settings.</param>
    /// <returns>The settings of a session that reads the file.</returns>
    protected SessionSettings SettingsOf(string json)
    {
        var directory = Path.Combine(Root, "settings");
        var path = Path.Combine(directory, Guid.NewGuid().ToString("N") + ".json");

        Directory.CreateDirectory(directory);
        File.WriteAllText(path, json);

        return new([path], new Dictionary<string, string>());
    }

    /// <summary>
    /// Writes the settings of a run that only reads, with an audit log, and with further settings.
    /// </summary>
    /// <param name="rules">The rules of the permissions, as JSON.</param>
    /// <returns>The settings.</returns>
    protected SessionSettings ReadOnlySettings(string rules = "[]") =>
        SettingsOf($$"""
            {
              "model": "scripted",
              "maxIterations": 5,
              "permissions": { "mode": "readOnly", "rules": {{rules}} },
              "audit": { "directory": {{JsonSerializer.Serialize(AuditDirectory)}} }
            }
            """);

    /// <summary>
    /// Gets the entries of the audit logs of the test.
    /// </summary>
    protected List<JsonElement> AuditEntries() =>
        [.. Directory.EnumerateFiles(AuditDirectory, "audit-*.jsonl")
            .Order(StringComparer.Ordinal)
            .SelectMany(File.ReadLines)
            .Select(line => JsonElement.Parse(line))];
}
