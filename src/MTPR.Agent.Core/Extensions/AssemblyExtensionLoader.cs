using System.Reflection;
using MTPR.Agent.Core.Abstractions.Extensions;
using MTPR.Agent.Core.Exceptions;
using MTPR.Agent.Core.Models.Extensions;
using MTPR.Agent.Core.Paths;

namespace MTPR.Agent.Core.Extensions;

/// <summary>
/// Loads an extension from the assembly that its manifest names, into a load context of its own.
/// The dependencies of the extension are the assemblies that lie next to that assembly.
/// </summary>
public sealed class AssemblyExtensionLoader : IExtensionLoader
{
    /// <inheritdoc />
    public ILoadedExtension Load(DiscoveredExtension extension)
    {
        ArgumentNullException.ThrowIfNull(extension);

        var manifest = extension.Manifest;
        var assemblyPath = Path.GetFullPath(Path.Combine(extension.Directory, manifest.Assembly));

        if (!RepositoryPath.IsInside(extension.Directory, assemblyPath))
        {
            throw new ExtensionException($"The assembly '{manifest.Assembly}' is outside the extension directory.");
        }

        if (!File.Exists(assemblyPath))
        {
            throw new ExtensionException($"The assembly '{manifest.Assembly}' was not found in the extension directory.");
        }

        var context = new ExtensionLoadContext(manifest.Id, assemblyPath);

        try
        {
            var type = context.LoadEntryAssembly().GetType(manifest.EntryType, throwOnError: false);

            if (type is null || type.IsAbstract || !typeof(IAgentExtension).IsAssignableFrom(type))
            {
                throw new ExtensionException(
                    $"The entry type '{manifest.EntryType}' must be a concrete type in '{manifest.Assembly}' that implements {nameof(IAgentExtension)}.");
            }

            return new LoadedAssemblyExtension(context, (IAgentExtension)Activator.CreateInstance(type)!);
        }
        catch (Exception exception)
        {
            context.Unload();

            if (exception is ExtensionException)
            {
                throw;
            }

            var cause = (exception as TargetInvocationException)?.InnerException ?? exception;

            throw new ExtensionException($"The assembly '{manifest.Assembly}' could not be loaded: {cause.Message}", cause);
        }
    }
}
