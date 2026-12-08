using System.Xml;
using MTPR.Agent.Core.Abstractions.Repositories;
using MTPR.Agent.Core.Engineering;
using MTPR.Agent.Core.Paths;

namespace MTPR.Agent.Core.Tools;

/// <summary>
/// Reads the files of a workspace that reference packages. A file that cannot be used is reported instead of failing the tool.
/// </summary>
internal static class PackageFiles
{
    private const long maxFileBytes = 1024 * 1024;

    /// <param name="scanner">Lists the files of the workspace.</param>
    /// <param name="workspaceRoot">The absolute workspace root.</param>
    /// <param name="scope">The file or the directory to read, relative to the workspace root; '.' for the whole workspace.</param>
    /// <param name="cancellationToken">Token used to cancel the call.</param>
    /// <returns>The files that reference a package, and the paths of the MSBuild files that could not be read.</returns>
    public static async Task<(IReadOnlyList<PackageFile> Files, IReadOnlyList<string> Unreadable)> ReadAsync(
        IRepositoryScanner scanner,
        string workspaceRoot,
        string scope,
        CancellationToken cancellationToken)
    {
        List<PackageFile> files = [];
        List<string> unreadable = [];

        foreach (var path in scanner.Scan(workspaceRoot).Where(path => PackageCatalog.IsPackageFile(path) && RepositoryPath.IsAtOrBelow(path, scope)))
        {
            var content = await readAsync(Path.Combine(workspaceRoot, path), cancellationToken);
            var declarations = content is null ? null : read(path, content.Text);

            if (declarations is null)
            {
                unreadable.Add(path);
            }
            else if (declarations.Count > 0)
            {
                files.Add(new(path, content!, declarations));
            }
        }

        return (files, unreadable);
    }

    private static async Task<Utf8TextFile?> readAsync(string fullPath, CancellationToken cancellationToken)
    {
        try
        {
            return new FileInfo(fullPath).Length > maxFileBytes ? null : await Utf8TextFile.ReadAsync(fullPath, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // A file that disappeared or is locked is reported with the files that cannot be read.
            return null;
        }
    }

    private static IReadOnlyList<PackageDeclaration>? read(string path, string text)
    {
        try
        {
            return PackageCatalog.Read(path, text);
        }
        catch (XmlException)
        {
            return null;
        }
    }
}
