using MTPR.Agent.Core.Abstractions.Extensions;
using MTPR.Agent.Core.Exceptions;
using MTPR.Agent.Core.Models.Extensions;

namespace MTPR.Agent.Core.Scanners;

/// <summary>
/// Finds extensions on disk. Every folder directly below an extension directory that contains a manifest is one extension.
/// A manifest that cannot be read or is not valid rejects its own folder only.
/// </summary>
public sealed class ExtensionScanner(IExtensionManifestParser parser) : IExtensionScanner
{
    private const long maxManifestBytes = 1024 * 1024;

    /// <inheritdoc />
    public async Task<ExtensionScanResult> ScanAsync(IReadOnlyList<string> directories, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(directories);

        List<DiscoveredExtension> extensions = [];
        List<RejectedExtension> rejected = [];
        Dictionary<string, string> directoriesById = new(StringComparer.Ordinal);

        foreach (var directory in directories.Where(Directory.Exists).SelectMany(listExtensionDirectories))
        {
            cancellationToken.ThrowIfCancellationRequested();

            try
            {
                var manifest = await readManifestAsync(directory, cancellationToken);

                if (!directoriesById.TryAdd(manifest.Id, directory))
                {
                    throw new ExtensionException(
                        $"The extension identifier '{manifest.Id}' is already used by '{directoriesById[manifest.Id]}'.");
                }

                extensions.Add(new(manifest, directory));
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                rejected.Add(new(directory, describe(exception)));
            }
        }

        return new(extensions, rejected);
    }

    private static IEnumerable<string> listExtensionDirectories(string root) =>
        Directory
            .EnumerateDirectories(root)
            .Where(directory => File.Exists(Path.Combine(directory, ExtensionManifest.FileName)))
            .Order(StringComparer.Ordinal);

    private async Task<ExtensionManifest> readManifestAsync(string directory, CancellationToken cancellationToken)
    {
        var path = Path.Combine(directory, ExtensionManifest.FileName);

        if (new FileInfo(path).Length > maxManifestBytes)
        {
            throw new ExtensionException($"The manifest is larger than {maxManifestBytes} bytes.");
        }

        return parser.Parse(await File.ReadAllTextAsync(path, cancellationToken));
    }

    private static string describe(Exception exception) =>
        exception is ExtensionException ? exception.Message : $"The manifest could not be read: {exception.Message}";
}
