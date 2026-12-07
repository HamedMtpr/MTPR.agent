using MTPR.Agent.Core.Abstractions.Extensions;
using MTPR.Agent.Core.Models.Extensions;
using MTPR.Agent.Core.Parsers;
using MTPR.Agent.Core.Scanners;
using MTPR.Agent.Core.Tests.Tools;
using MTPR.Agent.Core.Validators;

namespace MTPR.Agent.Core.Tests.Extensions;

public sealed class ExtensionScannerTests : WorkspaceTestBase
{
    private readonly ExtensionScanner scanner = new(new ExtensionManifestParser(new JsonSchemaValidator()));

    [Fact]
    public async Task ScanAsync_Should_FindEveryFolderWithManifest_InOrdinalOrder()
    {
        install("extensions", "zeta", "zeta");
        install("extensions", "alpha", "alpha");
        install("extensions", "Beta", "beta");
        Directory.CreateDirectory(PathOf("extensions/without-manifest"));
        File.WriteAllText(PathOf("extensions/readme.txt"), "A file is not an extension.");

        var actual = await scanner.ScanAsync([PathOf("extensions")], TestContext.Current.CancellationToken);

        actual.Extensions.Select(extension => extension.Manifest.Id).Should().Equal("beta", "alpha", "zeta");
        actual.Extensions.Select(extension => extension.Directory).Should().Equal(
            Path.Combine(PathOf("extensions"), "Beta"),
            Path.Combine(PathOf("extensions"), "alpha"),
            Path.Combine(PathOf("extensions"), "zeta"));
        actual.Rejected.Should().BeEmpty();
    }

    [Fact]
    public async Task ScanAsync_Should_ReadDirectoriesInGivenOrder_AndSkipMissingOnes()
    {
        install("user", "second", "second");
        install("bundled", "first", "first");

        var actual = await scanner.ScanAsync(
            [PathOf("bundled"), PathOf("missing"), PathOf("user")],
            TestContext.Current.CancellationToken);

        actual.Extensions.Select(extension => extension.Manifest.Id).Should().Equal("first", "second");
        actual.Rejected.Should().BeEmpty();
    }

    [Fact]
    public async Task ScanAsync_Should_KeepFirstExtension_When_IdentifierIsUsedTwice()
    {
        var first = install("bundled", "sample", "sample");
        var second = install("user", "sample-copy", "sample");

        var actual = await scanner.ScanAsync([PathOf("bundled"), PathOf("user")], TestContext.Current.CancellationToken);

        actual.Extensions.Should().ContainSingle().Which.Directory.Should().Be(first);
        var rejected = actual.Rejected.Should().ContainSingle().Which;
        rejected.Directory.Should().Be(second);
        rejected.Reason.Should().Be($"The extension identifier 'sample' is already used by '{first}'.");
    }

    [Fact]
    public async Task ScanAsync_Should_RejectInvalidManifest_AndKeepOtherExtensions()
    {
        var broken = ExtensionTestData.InstallManifest(PathOf("extensions"), "broken", "{ not json");
        install("extensions", "sample", "sample");

        var actual = await scanner.ScanAsync([PathOf("extensions")], TestContext.Current.CancellationToken);

        actual.Extensions.Should().ContainSingle().Which.Manifest.Id.Should().Be("sample");
        var rejected = actual.Rejected.Should().ContainSingle().Which;
        rejected.Directory.Should().Be(broken);
        rejected.Reason.Should().StartWith("The manifest is not valid JSON:");
    }

    [Fact]
    public async Task ScanAsync_Should_RejectManifest_When_FileIsTooLarge()
    {
        var manifest = ExtensionTestData.CreateManifestJson("sample");
        var oversized = manifest + new string(' ', 1024 * 1024);

        ExtensionTestData.InstallManifest(PathOf("extensions"), "sample", oversized);

        var actual = await scanner.ScanAsync([PathOf("extensions")], TestContext.Current.CancellationToken);

        actual.Extensions.Should().BeEmpty();
        actual.Rejected.Should().ContainSingle().Which.Reason.Should().Be("The manifest is larger than 1048576 bytes.");
    }

    [Fact]
    public async Task ScanAsync_Should_RejectManifestThatCannotBeRead_AndKeepOtherExtensions()
    {
        var locked = install("extensions", "locked", "locked");
        install("extensions", "sample", "sample");
        using var exclusive = new FileStream(
            Path.Combine(locked, ExtensionManifest.FileName),
            FileMode.Open,
            FileAccess.ReadWrite,
            FileShare.None);

        var actual = await scanner.ScanAsync([PathOf("extensions")], TestContext.Current.CancellationToken);

        actual.Extensions.Should().ContainSingle().Which.Manifest.Id.Should().Be("sample");
        var rejected = actual.Rejected.Should().ContainSingle().Which;
        rejected.Directory.Should().Be(locked);
        rejected.Reason.Should().StartWith("The manifest could not be read:");
    }

    [Fact]
    public async Task ScanAsync_Should_ReturnNothing_When_NoDirectoryIsGiven()
    {
        var actual = await scanner.ScanAsync([], TestContext.Current.CancellationToken);

        actual.Extensions.Should().BeEmpty();
        actual.Rejected.Should().BeEmpty();
    }

    [Fact]
    public async Task ScanAsync_Should_Stop_When_Cancelled()
    {
        install("extensions", "sample", "sample");
        using var source = new CancellationTokenSource();
        await source.CancelAsync();

        var act = () => scanner.ScanAsync([PathOf("extensions")], source.Token);

        await act.Should().ThrowAsync<OperationCanceledException>();
    }

    [Fact]
    public async Task ScanAsync_Should_Stop_When_CancelledWhileManifestIsRead()
    {
        install("extensions", "first", "first");
        install("extensions", "second", "second");
        using var source = new CancellationTokenSource();
        var cancelling = Substitute.For<IExtensionManifestParser>();
        cancelling.Parse(Arg.Any<string>()).Returns<ExtensionManifest>(_ =>
        {
            source.Cancel();

            throw new OperationCanceledException(source.Token);
        });

        var act = () => new ExtensionScanner(cancelling).ScanAsync([PathOf("extensions")], source.Token);

        // A cancellation is not a problem of the extension that was being read, so it ends the scan.
        await act.Should().ThrowAsync<OperationCanceledException>();
        cancelling.ReceivedWithAnyArgs(1).Parse(default!);
    }

    [Fact]
    public async Task ScanAsync_Should_Throw_When_DirectoriesAreNull()
    {
        var act = () => scanner.ScanAsync(null!, TestContext.Current.CancellationToken);

        await act.Should().ThrowAsync<ArgumentNullException>();
    }

    private string install(string root, string folder, string id) =>
        ExtensionTestData.InstallManifest(PathOf(root), folder, ExtensionTestData.CreateManifestJson(id));
}
