using MTPR.Agent.ProviderSimulator.Protocols;

namespace MTPR.Agent.ProviderSimulator;

/// <summary>
/// A provider that the simulator stands in for. Every provider has a path of its own on the address of the simulator,
/// which takes the place of the host name of the real service.
/// </summary>
public sealed class ProviderProfile
{
    private static readonly ChatCompletionsProtocol chatCompletions = new();

    private ProviderProfile(string name, ProviderProtocol protocol, bool keyRequired)
    {
        Name = name;
        Protocol = protocol;
        KeyRequired = keyRequired;
    }

    /// <summary>
    /// Gets OpenAI, which speaks the chat completions protocol and needs a key.
    /// </summary>
    public static ProviderProfile OpenAi { get; } = new("openai", chatCompletions, keyRequired: true);

    /// <summary>
    /// Gets GapGPT, which speaks the chat completions protocol and needs a key.
    /// </summary>
    public static ProviderProfile GapGpt { get; } = new("gapgpt", chatCompletions, keyRequired: true);

    /// <summary>
    /// Gets a hosted service that speaks the chat completions protocol and needs a key.
    /// </summary>
    public static ProviderProfile OpenAiCompatible { get; } = new("openai-compatible", chatCompletions, keyRequired: true);

    /// <summary>
    /// Gets a local server such as Ollama, which speaks the chat completions protocol and needs no key.
    /// </summary>
    public static ProviderProfile Local { get; } = new("local", chatCompletions, keyRequired: false);

    /// <summary>
    /// Gets Anthropic, which speaks the Messages protocol and needs a key.
    /// </summary>
    public static ProviderProfile Anthropic { get; } = new("anthropic", new MessagesProtocol(), keyRequired: true);

    /// <summary>
    /// Gets Google, which speaks the generate-content protocol and needs a key.
    /// </summary>
    public static ProviderProfile Google { get; } = new("google", new GenerateContentProtocol(), keyRequired: true);

    /// <summary>
    /// Gets every provider that the simulator stands in for.
    /// </summary>
    public static IReadOnlyList<ProviderProfile> All { get; } = [OpenAi, GapGpt, OpenAiCompatible, Local, Anthropic, Google];

    /// <summary>
    /// Gets the name of the provider, which is the first part of its path and the name in the store.
    /// </summary>
    public string Name { get; }

    /// <summary>
    /// Gets a value indicating whether a request without a key is rejected.
    /// </summary>
    public bool KeyRequired { get; }

    /// <summary>
    /// Gets the path that the base address of the provider ends with, for example <c>openai/v1/</c>.
    /// </summary>
    public string BasePath => $"{Name}/{Protocol.Root}";

    /// <summary>
    /// Gets the protocol that the provider speaks.
    /// </summary>
    internal ProviderProtocol Protocol { get; }
}
