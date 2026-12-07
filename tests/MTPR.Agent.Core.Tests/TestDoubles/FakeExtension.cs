using MTPR.Agent.Core.Abstractions.Extensions;
using MTPR.Agent.Core.Models.Extensions;

namespace MTPR.Agent.Core.Tests.TestDoubles;

public sealed class FakeExtension : IAgentExtension
{
    public Func<ExtensionContext, CancellationToken, Task<ExtensionContributions>> OnActivate { get; set; } =
        (_, _) => Task.FromResult(ExtensionContributions.None);

    public Func<CancellationToken, Task> OnDeactivate { get; set; } = _ => Task.CompletedTask;

    public ExtensionContext? Context { get; private set; }

    public int DeactivationCount { get; private set; }

    public Task<ExtensionContributions> ActivateAsync(ExtensionContext context, CancellationToken cancellationToken)
    {
        Context = context;

        return OnActivate(context, cancellationToken);
    }

    public Task DeactivateAsync(CancellationToken cancellationToken)
    {
        DeactivationCount++;

        return OnDeactivate(cancellationToken);
    }
}
