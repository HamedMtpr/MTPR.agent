using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Abstractions.Extensions;

namespace MTPR.Agent.Core.Models.Extensions;

/// <summary>
/// The capabilities that an extension adds to the agent.
/// </summary>
/// <param name="Tools">Tools that the language model may call.</param>
/// <param name="ContextProviders">Sources of knowledge for the instructions of a run.</param>
public sealed record ExtensionContributions(
    IReadOnlyList<ITool> Tools,
    IReadOnlyList<IContextProvider> ContextProviders)
{
    /// <summary>
    /// Gets the contributions of an extension that adds nothing.
    /// </summary>
    public static ExtensionContributions None { get; } = new([], []);
}
