using MTPR.Agent.Core.Models.Extensions;

namespace MTPR.Agent.Core.Abstractions.Extensions;

/// <summary>
/// Finds the extensions that are installed in a set of directories.
/// </summary>
public interface IExtensionScanner
{
    /// <summary>
    /// Reads the manifest of every extension directory.
    /// </summary>
    /// <param name="directories">Directories that contain one folder per extension. Missing directories are skipped.</param>
    /// <param name="cancellationToken">Token used to cancel the scan.</param>
    /// <returns>The extensions with a valid manifest, and the folders whose manifest was rejected.</returns>
    Task<ExtensionScanResult> ScanAsync(IReadOnlyList<string> directories, CancellationToken cancellationToken);
}
