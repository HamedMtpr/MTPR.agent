using MTPR.Agent.Core.Abstractions.Extensions;
using MTPR.Agent.Core.Models.Extensions;

namespace MTPR.Agent.Core.Tests.TestDoubles;

public sealed class StubExtensionScanner(Func<ExtensionScanResult> scan) : IExtensionScanner
{
    public StubExtensionScanner(params DiscoveredExtension[] extensions)
        : this(() => new(extensions, []))
    {
    }

    public IReadOnlyList<string> Directories { get; private set; } = [];

    public Task<ExtensionScanResult> ScanAsync(IReadOnlyList<string> directories, CancellationToken cancellationToken)
    {
        Directories = directories;
        cancellationToken.ThrowIfCancellationRequested();

        return Task.FromResult(scan());
    }
}
