using MTPR.Agent.Core.Models.Extensions;

namespace MTPR.Agent.Core.Abstractions.Extensions;

/// <summary>
/// Supplies knowledge that is added to the instructions of a run.
/// </summary>
public interface IContextProvider
{
    /// <summary>
    /// Returns the context for one run.
    /// </summary>
    /// <param name="request">Describes the run that asks for context.</param>
    /// <param name="cancellationToken">Token used to cancel the call. It is valid only during the call.</param>
    /// <returns>The sections to add, in the order they should appear. An empty list adds nothing.</returns>
    Task<IReadOnlyList<ContextSection>> GetContextAsync(ContextRequest request, CancellationToken cancellationToken);
}
