namespace MTPR.Agent.Core.Models.Knowledge;

/// <summary>
/// One namespace of the workspace: its size, its place and the namespaces it uses.
/// </summary>
/// <param name="Name">The name of the namespace.</param>
/// <param name="Types">The number of types that the namespace declares.</param>
/// <param name="Projects">The names of the projects whose files declare types of the namespace.</param>
/// <param name="Uses">The other namespaces of the workspace that the files of this namespace import.</param>
/// <param name="IsTestCode">Whether every project that declares types of the namespace is a test project.</param>
public sealed record NamespaceSummary(
    string Name,
    int Types,
    IReadOnlyList<string> Projects,
    IReadOnlyList<string> Uses,
    bool IsTestCode);
