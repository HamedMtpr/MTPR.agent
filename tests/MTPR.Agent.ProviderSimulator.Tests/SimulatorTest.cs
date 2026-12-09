using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Models;
using MTPR.Agent.ProviderSimulator.Models;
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
using Mtpr.TestUtilities;

namespace MTPR.Agent.ProviderSimulator.Tests;

/// <summary>
/// Base of the tests that run a simulator. Every test has a directory of its own for the database, and whatever it starts is stopped at its end.
/// </summary>
public abstract class SimulatorTest : IntegrationTest, IAsyncDisposable
{
    /// <summary>
    /// The key that the providers of a test send. It must not show up in anything that the simulator keeps.
    /// </summary>
    protected const string ProviderKey = "sk-test-0123456789-provider-key";

    private readonly List<SimulatorHost> simulators = [];
    private readonly List<IDisposable> disposables = [];

    protected SimulatorTest()
    {
        Root = Path.Combine(Path.GetTempPath(), "mtpr-simulator-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Root);
    }

    /// <summary>
    /// Gets the names of the providers that the simulator stands in for.
    /// </summary>
    public static TheoryData<string> Providers => [.. ProviderProfile.All.Select(profile => profile.Name)];

    protected static CancellationToken Token => TestContext.Current.CancellationToken;

    protected string Root { get; }

    /// <summary>
    /// Gets the options of a simulator that listens on a free port and keeps its database in the directory of the test.
    /// </summary>
    protected SimulatorOptions Options => new() { Port = 0, DatabasePath = PathOf("simulator.db") };

    public async ValueTask DisposeAsync()
    {
        disposables.ForEach(disposable => disposable.Dispose());

        foreach (var simulator in simulators)
        {
            await simulator.DisposeAsync();
        }

        Directory.Delete(Root, recursive: true);
        GC.SuppressFinalize(this);
    }

    protected static ProviderProfile ProfileOf(string name) => ProviderProfile.All.Single(profile => profile.Name == name);

    protected static ConversationMessage SystemMessage(string text) => new(ConversationMessage.System, text);

    protected static ConversationMessage UserMessage(string text) => new(ConversationMessage.User, text);

    protected static ConversationMessage AssistantMessage(string text) => new(ConversationMessage.Assistant, text);

    protected static LanguageModelRequest RequestOf(string model, params (ChatRole Role, string Content)[] messages) =>
        new(model, [.. messages.Select(message => new ChatMessage(message.Role, message.Content))]);

    /// <returns>The chunks of a stream, as the consumer of a provider collects them.</returns>
    protected static async Task<List<LanguageModelChunk>> CollectAsync(IAsyncEnumerable<LanguageModelChunk> stream)
    {
        List<LanguageModelChunk> chunks = [];

        await foreach (var chunk in stream)
        {
            chunks.Add(chunk);
        }

        return chunks;
    }

    protected string PathOf(string name) => Path.Combine(Root, name);

    protected async Task<SimulatorHost> StartAsync(SimulatorOptions? options = null)
    {
        var simulator = await SimulatorHost.StartAsync(options ?? Options, Token);

        simulators.Add(simulator);

        return simulator;
    }

    protected SimulatorClient ClientOf(SimulatorHost simulator) => Track(simulator.CreateClient());

    protected T Track<T>(T disposable)
        where T : IDisposable
    {
        disposables.Add(disposable);

        return disposable;
    }

    protected HttpClient HttpOf(SimulatorHost simulator, ProviderProfile profile, TimeSpan? timeout = null) =>
        Track(new HttpClient { BaseAddress = new(simulator.UrlOf(profile)), Timeout = timeout ?? TimeSpan.FromSeconds(100) });

    /// <returns>The provider of the agent for a profile of the simulator, with the address of the simulator as its base address.</returns>
    protected ILanguageModel ModelOf(SimulatorHost simulator, ProviderProfile profile, string key = ProviderKey, TimeSpan? timeout = null)
    {
        var http = HttpOf(simulator, profile, timeout);

        return profile.Name switch
        {
            "openai" => new OpenAiLanguageModel(http, new OpenAiOptions { ApiKey = key }),
            "gapgpt" => new GapGptLanguageModel(http, new GapGptOptions { ApiKey = key }),
            "openai-compatible" => new OpenAiCompatibleLanguageModel(http, new OpenAiCompatibleOptions { ApiKey = key }),
            "local" => new OpenAiCompatibleLanguageModel(http, new OpenAiCompatibleOptions()),
            "anthropic" => new AnthropicLanguageModel(http, new AnthropicOptions { ApiKey = key }),
            _ => new GoogleLanguageModel(http, new GoogleOptions { ApiKey = key }),
        };
    }

    /// <summary>
    /// Does what a responder does: takes the oldest waiting request and answers it.
    /// </summary>
    /// <returns>The request as the responder saw it, with its whole conversation.</returns>
    protected static async Task<Exchange> AnswerNextAsync(SimulatorClient client, SimulatedAnswer answer)
    {
        var request = await client.NextAsync(TimeSpan.FromSeconds(60), Token);

        request.Should().NotBeNull("a request of the provider should wait for its answer");
        await client.AnswerAsync(request.Id, answer, Token);

        return request;
    }
}
