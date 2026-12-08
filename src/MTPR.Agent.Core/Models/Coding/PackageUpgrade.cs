namespace MTPR.Agent.Core.Models.Coding;

/// <summary>
/// A package whose version a task changed.
/// </summary>
/// <param name="Name">The package identifier.</param>
/// <param name="FromVersion">The version before the change.</param>
/// <param name="ToVersion">The version after the change.</param>
public sealed record PackageUpgrade(string Name, string FromVersion, string ToVersion);
