using MTPR.Agent.Core.Abstractions.Agents;
using MTPR.Agent.Core.Extensions;
using MTPR.Agent.Core.Options;
using MTPR.Agent.Core.Parsers;
using MTPR.Agent.Core.Scanners;
using MTPR.Agent.Core.Validators;

namespace MTPR.Agent.Core.Factories;

/// <summary>
/// Composition root that wires the extension manager for extensions that are installed on disk.
/// </summary>
public static class ExtensionManagerFactory
{
    /// <summary>
    /// Creates a manager that discovers extensions by their manifest and loads each one from its assembly.
    /// </summary>
    /// <param name="options">Decides which extensions are started and how much they may contribute.</param>
    /// <param name="logger">Receives the lifecycle events of the extensions.</param>
    /// <returns>A manager whose extensions are not started yet. Dispose it to stop them.</returns>
    public static ExtensionManager Create(ExtensionOptions options, IAgentLogger logger)
    {
        var validator = new JsonSchemaValidator();

        return new ExtensionManager(
            new ExtensionScanner(new ExtensionManifestParser(validator)),
            new AssemblyExtensionLoader(),
            validator,
            logger,
            options);
    }
}
