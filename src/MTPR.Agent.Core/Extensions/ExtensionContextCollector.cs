using MTPR.Agent.Core.Abstractions.Extensions;
using MTPR.Agent.Core.Builders;
using MTPR.Agent.Core.Models.Agents;
using MTPR.Agent.Core.Models.Extensions;
using MTPR.Agent.Core.Options;

namespace MTPR.Agent.Core.Extensions;

/// <summary>
/// Collects the context of the active extensions for one run. A provider that fails or does not respond is reported and skipped.
/// The text is kept within the limits of the options, so that an extension cannot fill the context of the language model.
/// </summary>
/// <param name="options">The limits on time and on the size of the context.</param>
/// <param name="report">Reports a problem of one extension: the kind of event, the extension identifier and the message.</param>
internal sealed class ExtensionContextCollector(ExtensionOptions options, Action<AgentEventKind, string, string> report)
{
    public async Task<IReadOnlyList<ExtensionContextSection>> CollectAsync(
        IReadOnlyList<ActiveExtension> extensions,
        ContextRequest request,
        CancellationToken cancellationToken)
    {
        List<ExtensionContextSection> sections = [];
        var remaining = options.MaxContextCharacters;

        foreach (var extension in extensions)
        {
            var id = extension.Manifest.Id;
            var budget = new ContextBudget(Math.Min(remaining, options.MaxContextCharactersPerExtension));

            foreach (var provider in extension.ContextProviders)
            {
                sections.AddRange(await collectAsync(id, provider, request, budget, cancellationToken));
            }

            remaining -= budget.Used;

            if (budget.Exceeded)
            {
                report(AgentEventKind.ExtensionWarning, id, "The context was shortened because it exceeds the limit.");
            }
        }

        return sections;
    }

    private async Task<List<ExtensionContextSection>> collectAsync(
        string extensionId,
        IContextProvider provider,
        ContextRequest request,
        ContextBudget budget,
        CancellationToken cancellationToken)
    {
        List<ExtensionContextSection> sections = [];

        try
        {
            // The list is copied inside the time limit, because enumerating it runs code of the extension.
            var provided = await ExtensionInvoker.InvokeAsync(
                async token => (await provider.GetContextAsync(request, token)).ToArray(),
                options.HookTimeout,
                options.TimeProvider,
                cancellationToken);

            foreach (var section in provided.Where(section => !string.IsNullOrWhiteSpace(section.Content)))
            {
                var content = budget.Take(section.Content.Trim());

                if (content is not null)
                {
                    sections.Add(new(extensionId, ContextText.NormalizeTitle(section.Title), content));
                }
            }
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            report(AgentEventKind.ExtensionFailed, extensionId, $"A context provider failed: {exception.Message}");
        }

        return sections;
    }
}
