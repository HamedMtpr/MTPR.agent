using MTPR.Agent.Core.Abstractions;

namespace MTPR.Agent.Core.Models.Extensions;

/// <summary>
/// The host services that extensions receive. They are the services of the built-in tools.
/// </summary>
/// <param name="WorkspaceRoot">The absolute workspace root.</param>
/// <param name="CommandRunner">Runs external processes.</param>
/// <param name="CommandPolicy">Decides which commands may run.</param>
/// <param name="ApprovalService">Asks the user before changing operations.</param>
public sealed record ExtensionServices(
    string WorkspaceRoot,
    ICommandRunner CommandRunner,
    ICommandPolicy CommandPolicy,
    IApprovalService ApprovalService);
