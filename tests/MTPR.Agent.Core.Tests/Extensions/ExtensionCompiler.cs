using System.Collections.Concurrent;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Emit;
using MTPR.Agent.Core.Abstractions.Extensions;

namespace MTPR.Agent.Core.Tests.Extensions;

/// <summary>
/// Compiles the source of a test extension into an assembly of its own, the way an extension is built outside this solution:
/// it references only the shared framework, the assembly that defines the extension API, and the libraries it brings along.
/// Each source is compiled once for the whole test run.
/// </summary>
internal static class ExtensionCompiler
{
    private static readonly Lazy<IReadOnlyList<MetadataReference>> hostReferences = new(createHostReferences);

    private static readonly ConcurrentDictionary<(string Name, string Source, bool Symbols), Lazy<CompiledAssembly>> compiled = new();

    public static CompiledAssembly Compile(
        string assemblyName,
        string source,
        bool emitSymbols = false,
        params CompiledAssembly[] references) =>
        compiled
            .GetOrAdd(
                (assemblyName, source, emitSymbols),
                _ => new(() => compile(assemblyName, source, emitSymbols, references)))
            .Value;

    private static CompiledAssembly compile(string assemblyName, string source, bool emitSymbols, CompiledAssembly[] references)
    {
        var compilation = CSharpCompilation.Create(
            assemblyName,
            [CSharpSyntaxTree.ParseText(source, path: $"{assemblyName}.cs", encoding: Encoding.UTF8)],
            [.. hostReferences.Value, .. references.Select(reference => MetadataReference.CreateFromImage(reference.Image))],
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, optimizationLevel: OptimizationLevel.Release));

        using var image = new MemoryStream();
        using var symbols = emitSymbols ? new MemoryStream() : null;

        var result = compilation.Emit(
            image,
            symbols,
            options: new EmitOptions(debugInformationFormat: DebugInformationFormat.PortablePdb));

        result.Success.Should().BeTrue(string.Join(Environment.NewLine, result.Diagnostics));

        return new(assemblyName, image.ToArray(), symbols?.ToArray());
    }

    private static List<MetadataReference> createHostReferences()
    {
        var frameworkDirectory = Path.GetDirectoryName(typeof(object).Assembly.Location)!;
        var platformAssemblies = (string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!;

        // The images are read into memory, so that no file stays locked.
        return
        [
            .. platformAssemblies
                .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
                .Where(path => string.Equals(Path.GetDirectoryName(path), frameworkDirectory, StringComparison.OrdinalIgnoreCase))
                .Append(typeof(IAgentExtension).Assembly.Location)
                .Select(path => MetadataReference.CreateFromImage(File.ReadAllBytes(path)))
        ];
    }
}

/// <summary>
/// A compiled assembly that a test installs into an extension directory.
/// </summary>
internal sealed record CompiledAssembly(string Name, byte[] Image, byte[]? Symbols)
{
    public string WriteTo(string directory)
    {
        Directory.CreateDirectory(directory);

        var path = Path.Combine(directory, $"{Name}.dll");

        File.WriteAllBytes(path, Image);

        if (Symbols is not null)
        {
            File.WriteAllBytes(Path.ChangeExtension(path, ".pdb"), Symbols);
        }

        return path;
    }
}
