using System.Text.Json.Nodes;

namespace MTPR.Agent.Client;

/// <summary>
/// The settings of the runs of a service: the files that it was started with, the settings that its clients changed,
/// and the settings in effect after both. Secrets are never part of them.
/// </summary>
/// <param name="Files">The configuration files that the service was started with, the most general one first.</param>
/// <param name="Changes">The settings that clients changed through the protocol; they replace single settings of the files.</param>
/// <param name="Effective">The settings in effect; <see langword="null"/> when they cannot be used.</param>
/// <param name="Problem">Why the settings cannot be used; <see langword="null"/> when they can.</param>
public sealed record SettingsInfo(IReadOnlyList<string> Files, JsonObject Changes, JsonObject? Effective, string? Problem);
