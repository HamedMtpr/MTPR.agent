using MTPR.Agent.Core.Models.Knowledge;

namespace MTPR.Agent.Core.Tests.Knowledge;

internal static class KnowledgeTestData
{
    public static readonly DateTimeOffset Today = new(2026, 12, 7, 9, 30, 0, TimeSpan.Zero);

    public static CodeSymbol Symbol(
        string name,
        CodeSymbolKind kind = CodeSymbolKind.Method,
        string path = "src/App/Code.cs",
        int line = 1,
        string containingType = "",
        string @namespace = "",
        string? signature = null,
        string summary = "") =>
        new(name, kind, containingType, @namespace, path, line, signature ?? name, summary);

    public static SourceFileSymbols File(string path, params CodeSymbol[] symbols) =>
        new(path, [], [.. symbols.Select(symbol => symbol with { Path = path })]);

    public static ProjectDependencies Project(
        string path,
        bool isTestProject = false,
        string outputType = "Library",
        int layer = 0,
        IReadOnlyList<string>? dependencies = null,
        IReadOnlyList<string>? packages = null,
        IReadOnlyList<string>? targetFrameworks = null) =>
        new(
            path,
            Path.GetFileNameWithoutExtension(path),
            isTestProject,
            outputType,
            targetFrameworks ?? [],
            layer,
            dependencies ?? [],
            [],
            [],
            [],
            [],
            packages ?? []);

    public static MemoryEntry Note(string title, string content, int daysAgo = 0) =>
        new(MemoryKind.Note, title, content, Today.AddDays(-daysAgo));

    public static MemoryEntry Run(string title, string content, int daysAgo = 0) =>
        new(MemoryKind.Run, title, content, Today.AddDays(-daysAgo));
}
