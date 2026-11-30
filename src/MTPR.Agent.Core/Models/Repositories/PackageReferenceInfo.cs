namespace MTPR.Agent.Core.Models.Repositories;

/// <summary>
/// A NuGet package referenced by a project.
/// </summary>
/// <param name="Name">The package identifier.</param>
/// <param name="Version">The version, or <see langword="null"/> when versions are managed centrally.</param>
public sealed record PackageReferenceInfo(string Name, string? Version);
