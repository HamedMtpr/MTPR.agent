using System.Text.Json.Nodes;

namespace MTPR.Agent.Client;

/// <summary>
/// The settings of the runs of a service, or of one of its sessions: the files that the service was started with, the settings that clients
/// changed, and the settings in effect after both. Secrets are never part of them.
/// </summary>
/// <param name="Files">The configuration files that the service was started with, the most general one first.</param>
/// <param name="Changes">
/// The settings that clients changed through the protocol. Those of the service replace single settings of the files,
/// and those of a session replace the settings of the service for this session.
/// </param>
/// <param name="Effective">The settings in effect; <see langword="null"/> when they cannot be used.</param>
/// <param name="Problem">
/// Why no run starts with the settings; <see langword="null"/> when nothing is wrong with them. Settings that are in effect have a problem
/// as well when they limit the cost and nobody gave the price of the model.
/// </param>
public sealed record SettingsInfo(IReadOnlyList<string> Files, JsonObject Changes, JsonObject? Effective, string? Problem);
