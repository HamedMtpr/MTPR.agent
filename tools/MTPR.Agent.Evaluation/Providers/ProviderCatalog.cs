using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Hosting;
using MTPR.Agent.ProviderSimulator;

namespace MTPR.Agent.Evaluation.Providers;

/// <summary>
/// The providers of the agent as the session host knows them, with the failures of the evaluation.
/// </summary>
internal static class ProviderCatalog
{
    /// <summary>
    /// The provider that is used when none is named: the first provider of the agent.
    /// </summary>
    public const string Default = Hosting.ProviderCatalog.Default;

    /// <summary>
    /// Gets the names of the providers.
    /// </summary>
    public static IReadOnlyList<string> Names => Hosting.ProviderCatalog.Names;

    /// <summary>
    /// Gets the address of the service of a provider, as the provider names it by default.
    /// </summary>
    /// <exception cref="EvaluationException">No provider has the name.</exception>
    public static string AddressOf(string provider) => evaluate(() => Hosting.ProviderCatalog.AddressOf(provider));

    /// <summary>
    /// Gets a provider as the provider simulator knows it, which stands in for its service.
    /// </summary>
    /// <exception cref="EvaluationException">No provider has the name.</exception>
    public static ProviderProfile ProfileOf(string provider) =>
        ProviderProfile.All.FirstOrDefault(candidate => candidate.Name == provider)
        ?? throw new EvaluationException($"The provider '{provider}' is not known. The providers are {Texts.Quote(Names)}.");

    /// <summary>
    /// Creates a provider.
    /// </summary>
    /// <param name="provider">The name of the provider.</param>
    /// <param name="http">The HTTP client whose base address is the address of the service, or of the simulator that stands in for it.</param>
    /// <param name="key">The key of the service; empty for a service that needs none.</param>
    /// <returns>The provider.</returns>
    /// <exception cref="EvaluationException">No provider has the name.</exception>
    public static ILanguageModel Create(string provider, HttpClient http, string key) => evaluate(() => Hosting.ProviderCatalog.Create(provider, http, key));

    private static T evaluate<T>(Func<T> work)
    {
        try
        {
            return work();
        }
        catch (HostingException exception)
        {
            throw new EvaluationException(exception.Message, exception);
        }
    }
}
