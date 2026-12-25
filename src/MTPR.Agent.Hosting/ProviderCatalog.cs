using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Providers.Anthropic;
using MTPR.Agent.Providers.Anthropic.Options;
using MTPR.Agent.Providers.GapGpt;
using MTPR.Agent.Providers.GapGpt.Options;
using MTPR.Agent.Providers.Google;
using MTPR.Agent.Providers.Google.Options;
using MTPR.Agent.Providers.OpenAi;
using MTPR.Agent.Providers.OpenAi.Options;
using MTPR.Agent.Providers.OpenAiCompatible;
using MTPR.Agent.Providers.OpenAiCompatible.Options;

namespace MTPR.Agent.Hosting;

/// <summary>
/// Creates a provider of the agent from its name, its address and its key. The names are the names under which the provider simulator
/// stands in for the providers. The evaluation runner and the agent service create their providers here.
/// </summary>
public static class ProviderCatalog
{
    /// <summary>
    /// The provider that is used when none is named: the first provider of the agent.
    /// </summary>
    public const string Default = "gapgpt";

    private static readonly Dictionary<string, Entry> providers = new(StringComparer.Ordinal)
    {
        ["gapgpt"] = new(new GapGptOptions().BaseUrl, (http, key) => new GapGptLanguageModel(http, new() { ApiKey = key })),
        ["openai"] = new(new OpenAiOptions().BaseUrl, (http, key) => new OpenAiLanguageModel(http, new() { ApiKey = key })),
        ["openai-compatible"] = new(new OpenAiCompatibleOptions().BaseUrl, (http, key) => new OpenAiCompatibleLanguageModel(http, new() { ApiKey = key })),
        ["local"] = new(new OpenAiCompatibleOptions().BaseUrl, (http, key) => new OpenAiCompatibleLanguageModel(http, new() { ApiKey = key }), NeedsKey: false),
        ["anthropic"] = new(new AnthropicOptions().BaseUrl, (http, key) => new AnthropicLanguageModel(http, new() { ApiKey = key })),
        ["google"] = new(new GoogleOptions().BaseUrl, (http, key) => new GoogleLanguageModel(http, new() { ApiKey = key })),
    };

    /// <summary>
    /// Gets the names of the providers.
    /// </summary>
    public static IReadOnlyList<string> Names { get; } = [.. providers.Keys];

    /// <summary>
    /// Gets the address of the service of a provider, as the provider names it by default.
    /// </summary>
    /// <param name="provider">The name of the provider.</param>
    /// <returns>The address.</returns>
    /// <exception cref="HostingException">No provider has the name.</exception>
    public static string AddressOf(string provider) => find(provider).Address;

    /// <summary>
    /// Says whether the service of a provider asks for a key. A server on the machine of the user does not.
    /// </summary>
    /// <param name="provider">The name of the provider.</param>
    /// <returns><see langword="true"/> when the service asks for a key.</returns>
    /// <exception cref="HostingException">No provider has the name.</exception>
    public static bool NeedsKey(string provider) => find(provider).NeedsKey;

    /// <summary>
    /// Creates a provider.
    /// </summary>
    /// <param name="provider">The name of the provider.</param>
    /// <param name="http">The HTTP client whose base address is the address of the service, or of the simulator that stands in for it.</param>
    /// <param name="key">The key of the service; empty for a service that needs none.</param>
    /// <returns>The provider.</returns>
    /// <exception cref="HostingException">No provider has the name.</exception>
    public static ILanguageModel Create(string provider, HttpClient http, string key) => find(provider).Create(http, key);

    private static Entry find(string provider) =>
        providers.GetValueOrDefault(provider)
        ?? throw new HostingException($"The provider '{provider}' is not known. The providers are {string.Join(", ", Names.Select(name => $"'{name}'"))}.");

    private sealed record Entry(string Address, Func<HttpClient, string, ILanguageModel> Create, bool NeedsKey = true);
}
