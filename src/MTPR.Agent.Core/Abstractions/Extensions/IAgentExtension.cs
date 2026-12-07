using MTPR.Agent.Core.Models.Extensions;

namespace MTPR.Agent.Core.Abstractions.Extensions;

/// <summary>
/// A set of capabilities that is added to the agent without changing its core.
/// </summary>
public interface IAgentExtension
{
    /// <summary>
    /// Starts the extension and returns the capabilities it adds.
    /// When the token is cancelled, the host no longer waits for the start: the extension releases what it acquired,
    /// because <see cref="DeactivateAsync"/> is called only for an extension that finished starting.
    /// </summary>
    /// <param name="context">The services and settings that the host gives to this extension.</param>
    /// <param name="cancellationToken">Token used to cancel the activation. It is valid only during the call.</param>
    /// <returns>The tools and context providers of the extension.</returns>
    Task<ExtensionContributions> ActivateAsync(ExtensionContext context, CancellationToken cancellationToken);

    /// <summary>
    /// Stops the extension and releases what it holds.
    /// </summary>
    /// <param name="cancellationToken">Token used to cancel the deactivation. It is valid only during the call.</param>
    /// <returns>A task that completes when the extension has stopped.</returns>
    Task DeactivateAsync(CancellationToken cancellationToken);
}
