namespace MTPR.Agent.Core.Models.Repositories;

/// <summary>
/// A project file found in the repository.
/// </summary>
/// <param name="Path">The project file path relative to the repository root, using '/' separators.</param>
/// <param name="Name">The project name without extension.</param>
/// <param name="TargetFrameworks">The target framework monikers.</param>
/// <param name="OutputType">The output type, such as <c>Exe</c> or <c>Library</c>.</param>
/// <param name="IsTestProject">Whether the project contains tests.</param>
/// <param name="PackageReferences">The referenced NuGet packages.</param>
/// <param name="ProjectReferences">The referenced projects as repository-relative paths.</param>
/// <param name="CompileRemoves">The <c>Compile Remove</c> patterns as written, relative to the project directory, using '/' separators.</param>
public sealed record ProjectInfo(
    string Path,
    string Name,
    IReadOnlyList<string> TargetFrameworks,
    string OutputType,
    bool IsTestProject,
    IReadOnlyList<PackageReferenceInfo> PackageReferences,
    IReadOnlyList<string> ProjectReferences,
    IReadOnlyList<string> CompileRemoves);
