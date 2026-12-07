using System.Runtime.CompilerServices;
using System.Runtime.Loader;
using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Abstractions.Extensions;
using MTPR.Agent.Core.Exceptions;
using MTPR.Agent.Core.Extensions;
using MTPR.Agent.Core.Models.Extensions;
using MTPR.Agent.Core.Policies;
using MTPR.Agent.Core.Tests.TestDoubles;
using MTPR.Agent.Core.Tests.Tools;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Extensions;

public sealed class AssemblyExtensionLoaderTests : WorkspaceTestBase
{
    private readonly AssemblyExtensionLoader loader = new();

    [Fact]
    public void Load_Should_CreateEntryObject_InLoadContextOfExtension()
    {
        var extension = install("sample", ExtensionSources.Greeter);

        using var loaded = loader.Load(extension);

        var context = AssemblyLoadContext.GetLoadContext(loaded.Extension.GetType().Assembly)!;

        loaded.Extension.GetType().FullName.Should().Be(ExtensionTestData.EntryType);
        context.Name.Should().Be("extension:sample");
        context.IsCollectible.Should().BeTrue();
        context.Should().NotBeSameAs(AssemblyLoadContext.Default);
    }

    [Fact]
    public async Task Load_Should_ResolveLibrary_ThatLiesNextToEntryAssembly()
    {
        var extension = install("sample", ExtensionSources.DependencyUser, libraryVersion: "1.0");

        using var loaded = loader.Load(extension);

        var tool = await activateOnlyToolAsync(loaded, extension);
        var result = await tool.ExecuteAsync(CreateCall("sample__version", "{}"), TestContext.Current.CancellationToken);

        result.Content.Should().Be("1.0");
        AssemblyLoadContext.GetLoadContext(tool.GetType().Assembly)!.Assemblies.Select(assembly => assembly.GetName().Name)
            .Should().BeEquivalentTo("Sample.Extension", "Shared.Library");
    }

    [Fact]
    public async Task Load_Should_ResolveLibrary_When_EntryAssemblyLiesInSubfolder()
    {
        var installed = install("sample", ExtensionSources.DependencyUser, libraryVersion: "1.0");
        var binaries = Directory.CreateDirectory(Path.Combine(installed.Directory, "bin")).FullName;

        foreach (var file in Directory.GetFiles(installed.Directory, "*.dll"))
        {
            File.Move(file, Path.Combine(binaries, Path.GetFileName(file)));
        }

        var extension = installed with { Manifest = installed.Manifest with { Assembly = "bin/Sample.Extension.dll" } };

        using var loaded = loader.Load(extension);

        var tool = await activateOnlyToolAsync(loaded, extension);
        var result = await tool.ExecuteAsync(CreateCall("sample__version", "{}"), TestContext.Current.CancellationToken);

        // The libraries of an extension are the assemblies next to its entry assembly.
        result.Content.Should().Be("1.0");
    }

    [Fact]
    public async Task Load_Should_KeepLibrariesOfExtensionsApart()
    {
        var first = install("first", ExtensionSources.DependencyUser, libraryVersion: "1.0");
        var second = install("second", ExtensionSources.DependencyUser, libraryVersion: "2.0");

        using var firstLoaded = loader.Load(first);
        using var secondLoaded = loader.Load(second);

        var firstTool = await activateOnlyToolAsync(firstLoaded, first);
        var secondTool = await activateOnlyToolAsync(secondLoaded, second);

        // Both extensions use a library with the same name. Each one gets the version it brought along.
        (await firstTool.ExecuteAsync(CreateCall("first__version", "{}"), TestContext.Current.CancellationToken)).Content.Should().Be("1.0");
        (await secondTool.ExecuteAsync(CreateCall("second__version", "{}"), TestContext.Current.CancellationToken)).Content.Should().Be("2.0");
        firstTool.GetType().Should().NotBe(secondTool.GetType());
    }

    [Fact]
    public void Load_Should_UseExtensionApiOfHost_When_ExtensionBringsItsOwnCopy()
    {
        var extension = install("sample", ExtensionSources.Greeter);
        var hostAssembly = typeof(IAgentExtension).Assembly.Location;

        File.Copy(hostAssembly, Path.Combine(extension.Directory, Path.GetFileName(hostAssembly)));

        using var loaded = loader.Load(extension);

        // A second copy of the API would define other types, and the entry type would not implement the interface of the host.
        loaded.Extension.GetType().GetInterfaces().Should().Contain(typeof(IAgentExtension));
        AssemblyLoadContext.GetLoadContext(loaded.Extension.GetType().Assembly)!.Assemblies.Should().ContainSingle();
    }

    [Fact]
    public async Task Load_Should_NotLockFilesOfExtension()
    {
        var extension = install("sample", ExtensionSources.Greeter);

        using var loaded = loader.Load(extension);

        Directory.Delete(extension.Directory, recursive: true);

        // The directory is gone while the extension is loaded, and the loaded code keeps working.
        Directory.Exists(extension.Directory).Should().BeFalse();
        var tool = await activateOnlyToolAsync(loaded, extension);
        var result = await tool.ExecuteAsync(CreateCall("sample__greet", """{ "name": "Ada" }"""), TestContext.Current.CancellationToken);
        result.Content.Should().Be("Hello, Ada!");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Load_Should_UseSymbols_When_TheyLieNextToAssembly(bool emitSymbols)
    {
        var extension = install("sample", ExtensionSources.Faulty, emitSymbols);

        using var loaded = loader.Load(extension);

        var act = () => loaded.Extension.ActivateAsync(createContext(extension), TestContext.Current.CancellationToken);
        var exception = (await act.Should().ThrowAsync<InvalidOperationException>()).Which;

        exception.StackTrace!.Contains("Sample.Extension.cs:line", StringComparison.Ordinal).Should().Be(emitSymbols);
    }

    [Theory]
    [InlineData("Sample.Missing")]
    [InlineData("Sample.AbstractExtension")]
    [InlineData("Sample.NotAnExtension")]
    public void Load_Should_Reject_When_EntryTypeIsNotConcreteExtension(string entryType)
    {
        var extension = install("sample", ExtensionSources.UnusableEntryTypes, entryType: entryType);

        var act = () => loader.Load(extension);

        act.Should().Throw<ExtensionException>().WithMessage(
            $"The entry type '{entryType}' must be a concrete type in 'Sample.Extension.dll' that implements IAgentExtension.");
    }

    [Fact]
    public void Load_Should_ReportCause_When_ConstructorOfEntryTypeThrows()
    {
        var extension = install("sample", ExtensionSources.UnusableEntryTypes, entryType: "Sample.ThrowingExtension");

        var act = () => loader.Load(extension);

        act.Should().Throw<ExtensionException>()
            .WithMessage("The assembly 'Sample.Extension.dll' could not be loaded: The constructor failed.")
            .WithInnerException<InvalidOperationException>();
    }

    [Fact]
    public void Load_Should_Reject_When_EntryTypeHasNoParameterlessConstructor()
    {
        var extension = install("sample", ExtensionSources.UnusableEntryTypes, entryType: "Sample.ParameterizedExtension");

        var act = () => loader.Load(extension);

        act.Should().Throw<ExtensionException>()
            .WithMessage("The assembly 'Sample.Extension.dll' could not be loaded:*Sample.ParameterizedExtension*")
            .WithInnerException<MissingMethodException>();
    }

    [Fact]
    public void Load_Should_Reject_When_AssemblyIsMissing()
    {
        var extension = new DiscoveredExtension(ExtensionTestData.CreateManifest("sample"), PathOf("extensions/sample"));

        var act = () => loader.Load(extension);

        act.Should().Throw<ExtensionException>().WithMessage("The assembly 'Sample.Extension.dll' was not found in the extension directory.");
    }

    [Fact]
    public void Load_Should_Reject_When_AssemblyIsOutsideExtensionDirectory()
    {
        var other = install("other", ExtensionSources.Greeter);
        var relative = new DiscoveredExtension(
            ExtensionTestData.CreateManifest("sample", assembly: "../other/Sample.Extension.dll"),
            PathOf("extensions/sample"));
        var absolute = new DiscoveredExtension(
            ExtensionTestData.CreateManifest("sample", assembly: Path.Combine(other.Directory, ExtensionTestData.AssemblyName)),
            PathOf("extensions/sample"));

        var loadRelative = () => loader.Load(relative);
        var loadAbsolute = () => loader.Load(absolute);

        loadRelative.Should().Throw<ExtensionException>().WithMessage("*is outside the extension directory.");
        loadAbsolute.Should().Throw<ExtensionException>().WithMessage("*is outside the extension directory.");
    }

    [Fact]
    public void Load_Should_Reject_When_FileIsNotAnAssembly()
    {
        var extension = new DiscoveredExtension(ExtensionTestData.CreateManifest("sample"), PathOf("extensions/sample"));

        Directory.CreateDirectory(extension.Directory);
        File.WriteAllText(Path.Combine(extension.Directory, ExtensionTestData.AssemblyName), "This is not an assembly.");

        var act = () => loader.Load(extension);

        act.Should().Throw<ExtensionException>()
            .WithMessage("The assembly 'Sample.Extension.dll' could not be loaded:*")
            .WithInnerException<BadImageFormatException>();
    }

    [Fact]
    public void Load_Should_Throw_When_ExtensionIsNull()
    {
        var act = () => loader.Load(null!);

        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Dispose_Should_StartUnloadingOfExtension()
    {
        var loaded = loader.Load(install("sample", ExtensionSources.Greeter));
        var context = AssemblyLoadContext.GetLoadContext(loaded.Extension.GetType().Assembly)!;
        var unloadingCount = 0;

        context.Unloading += _ => unloadingCount++;

        loaded.Dispose();
        loaded.Dispose();

        unloadingCount.Should().Be(1);
    }

    [Fact]
    public void Dispose_Should_ReleaseCodeOfExtension_When_NothingRefersToIt()
    {
        var context = loadAndDispose(install("sample", ExtensionSources.DependencyUser, libraryVersion: "1.0"));

        ExtensionTestData.WaitUntilCollected(context).Should().BeTrue();
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private WeakReference loadAndDispose(DiscoveredExtension extension)
    {
        var loaded = loader.Load(extension);
        var context = new WeakReference(AssemblyLoadContext.GetLoadContext(loaded.Extension.GetType().Assembly));

        loaded.Dispose();

        return context;
    }

    private async Task<ITool> activateOnlyToolAsync(ILoadedExtension loaded, DiscoveredExtension extension)
    {
        var contributions = await loaded.Extension.ActivateAsync(createContext(extension), TestContext.Current.CancellationToken);

        return contributions.Tools.Should().ContainSingle().Which;
    }

    private ExtensionContext createContext(DiscoveredExtension extension) =>
        new(
            extension.Manifest,
            extension.Directory,
            PathOf("workspace"),
            JsonTestData.Parse("{}"),
            new WorkspacePathPolicy(PathOf("workspace")),
            new StubApprovalService(approved: true),
            new StubCommandRunner(),
            new CommandAllowListPolicy([]));

    private DiscoveredExtension install(
        string id,
        string source,
        bool emitSymbols = false,
        string? libraryVersion = null,
        string entryType = ExtensionTestData.EntryType)
    {
        var installed = ExtensionTestData.InstallExtension(PathOf("extensions"), id, source, emitSymbols, libraryVersion);

        return installed with { Manifest = installed.Manifest with { EntryType = entryType } };
    }
}
