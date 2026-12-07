using System.Text.Json;
using MTPR.Agent.Core.Abstractions;

namespace MTPR.Agent.Core.Models.Extensions;

/// <summary>
/// Everything the host gives to one extension when it starts.
/// </summary>
/// <param name="manifest">The manifest of the extension.</param>
/// <param name="directory">The absolute directory in which the extension is installed.</param>
/// <param name="workspaceRoot">The absolute workspace root.</param>
/// <param name="configuration">The validated settings of the extension as a JSON object.</param>
/// <param name="pathPolicy">Confines file access to the workspace.</param>
/// <param name="approvalService">Asks the user before changing operations.</param>
/// <param name="commandRunner">Runs external processes.</param>
/// <param name="commandPolicy">Decides which commands may run.</param>
public sealed class ExtensionContext(
    ExtensionManifest manifest,
    string directory,
    string workspaceRoot,
    JsonElement configuration,
    IPathPolicy pathPolicy,
    IApprovalService approvalService,
    ICommandRunner commandRunner,
    ICommandPolicy commandPolicy)
{
    /// <summary>
    /// Gets the manifest of the extension.
    /// </summary>
    public ExtensionManifest Manifest { get; } = manifest;

    /// <summary>
    /// Gets the absolute directory in which the extension is installed. Use it to find the files of the extension.
    /// </summary>
    public string Directory { get; } = directory;

    /// <summary>
    /// Gets the absolute workspace root.
    /// </summary>
    public string WorkspaceRoot { get; } = workspaceRoot;

    /// <summary>
    /// Gets the settings of the extension as a JSON object. It is empty when the user configured nothing.
    /// </summary>
    public JsonElement Configuration { get; } = configuration;

    /// <summary>
    /// Gets the policy that resolves paths inside the workspace and rejects every other path.
    /// </summary>
    public IPathPolicy PathPolicy { get; } = pathPolicy;

    /// <summary>
    /// Gets the service that asks the user before an action changes the development environment.
    /// </summary>
    public IApprovalService ApprovalService { get; } = approvalService;

    /// <summary>
    /// Gets the runner that starts external processes without a shell.
    /// </summary>
    public ICommandRunner CommandRunner { get; } = commandRunner;

    /// <summary>
    /// Gets the policy that decides which command lines may run.
    /// </summary>
    public ICommandPolicy CommandPolicy { get; } = commandPolicy;
}
