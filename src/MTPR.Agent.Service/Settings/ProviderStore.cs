using System.Text.Json;
using Microsoft.AspNetCore.Http;
using MTPR.Agent.Client;
using MTPR.Agent.Hosting;
using MTPR.Agent.Service.Protocol;

namespace MTPR.Agent.Service.Settings;

/// <summary>
/// The provider that the runs of a service call: its name, its address and its key. A service that is started with a provider, an address
/// or a key calls that provider. A service that is started without them calls the provider that a client chose before, which lies in the
/// data directory, and the first provider of the agent when no client chose one. A client changes the choice while the service runs,
/// for the runs that start from then on, or only the key of a provider, which leaves the choice as it is. A key that a client sends is held
/// in the memory of the service until it stops, and is written nowhere; a client can name an environment variable of the service that holds
/// the key instead, and the name of the variable is kept. What a client sees of a key is its revision, which is another one as soon as the key
/// is another one.
/// </summary>
internal sealed class ProviderStore : IDisposable
{
    // The runs learn a key that a client sent as the value of a variable with this beginning, whose name says that its value is a secret.
    private const string keyVariablePrefix = "MTPR_SERVICE_KEY_";

    private const string bothNamed = "A request names the key of a provider or the environment variable that holds it, not both.";

    private readonly Lock gate = new();
    private readonly string file;
    private readonly IReadOnlyDictionary<string, string> environment;
    private readonly TimeSpan timeout;
    private readonly Dictionary<string, HeldKey> keys = new(StringComparer.Ordinal);
    private readonly Dictionary<Uri, HttpClient> connections = [];
    private Choice choice;

    /// <summary>
    /// Initializes the store with the provider of the options, or with the choice that a client made before.
    /// </summary>
    /// <param name="options">How the service runs.</param>
    /// <exception cref="HostingException">The options name a provider that the agent does not have.</exception>
    public ProviderStore(ServiceOptions options)
    {
        file = Path.Combine(options.DataDirectory, "provider.json");
        environment = options.Environment;
        timeout = options.ModelTimeout;

        if (options.Provider is not null || options.Address is not null || options.Key.Length > 0)
        {
            var provider = options.Provider ?? ProviderCatalog.Default;

            // The catalog refuses a provider that the agent does not have, also when the options name an address for it.
            Uri own = new(ProviderCatalog.AddressOf(provider));

            choice = new(provider, options.Address ?? own, null);

            if (options.Key.Length > 0)
            {
                hold(provider, options.Key);
            }

            return;
        }

        choice = read() ?? new(ProviderCatalog.Default, new(ProviderCatalog.AddressOf(ProviderCatalog.Default)), null);

        // A variable that holds no key any more leaves the provider without a key, and the service says so when it describes itself.
        if (choice.KeyVariable is { } variable)
        {
            hold(choice.Provider, ProviderKey.InVariable(variable, environment));
        }
    }

    /// <summary>
    /// Gets the provider that the runs call.
    /// </summary>
    public ProviderState Current
    {
        get
        {
            lock (gate)
            {
                return describe();
            }
        }
    }

    /// <summary>
    /// Gets the environment variables that the runs read: those of the service, and the keys that clients sent, so that the agent
    /// removes them from what it sends to the model and from what it records, as it removes the value of every variable that holds a secret.
    /// </summary>
    public IReadOnlyDictionary<string, string> Environment
    {
        get
        {
            lock (gate)
            {
                Dictionary<string, string> variables = new(environment);

                foreach (var (provider, key) in keys)
                {
                    variables[keyVariablePrefix + provider.ToUpperInvariant().Replace('-', '_')] = key.Value;
                }

                return variables;
            }
        }
    }

    /// <summary>
    /// Chooses the provider that the runs call from now on, and keeps the choice for a service that starts later.
    /// </summary>
    /// <param name="request">The provider, its address, and its key or the environment variable that holds it.</param>
    /// <returns>The provider after the change.</returns>
    /// <exception cref="ProtocolException">The provider is not known, or the address, the key or the variable cannot be used.</exception>
    public ProviderState Change(ProviderRequest request)
    {
        if (!isKnown(request.Provider))
        {
            throw refused(notKnown(request.Provider));
        }

        if (request.Key is not null && request.KeyVariable is not null)
        {
            throw refused(bothNamed);
        }

        var address = string.IsNullOrWhiteSpace(request.Address)
            ? new(ProviderCatalog.AddressOf(request.Provider))
            : ProviderAddress.Parse(request.Address.Trim()) ?? throw refused(ProviderAddress.ProblemOf(request.Address));

        lock (gate)
        {
            var (key, variable) = keyAfter(request.Provider, request.Key, request.KeyVariable);

            keep(new(request.Provider, address, variable));
            hold(request.Provider, key);

            return describe();
        }
    }

    /// <summary>
    /// Changes the key of a provider, and neither the provider that the runs call nor its address. A client that only has a key to give
    /// need not know what the runs call, which another client can change at the same time.
    /// </summary>
    /// <param name="provider">The provider that the key belongs to. The runs need not call it.</param>
    /// <param name="request">The key, or the environment variable that holds it.</param>
    /// <returns>The provider that the runs call.</returns>
    /// <exception cref="ProtocolException">The provider is not known, or the key or the variable cannot be used.</exception>
    public ProviderState ChangeKey(string provider, KeyRequest request)
    {
        if (!isKnown(provider))
        {
            throw new ProtocolException(StatusCodes.Status404NotFound, notKnown(provider));
        }

        // One of the two says what the key is from now on. A request with neither would change nothing and look as if it had.
        if ((request.Key is null) == (request.KeyVariable is null))
        {
            throw refused(request.Key is null ? "A request names the key of a provider or the environment variable that holds it." : bothNamed);
        }

        lock (gate)
        {
            var (key, variable) = keyAfter(provider, request.Key, request.KeyVariable);

            // The variable is kept with the choice. Without another variable nothing of the choice changes, so it is not written: a service that
            // was started with a provider would otherwise put it in the place of the one that a client chose before.
            if (provider == choice.Provider && variable != choice.KeyVariable)
            {
                keep(choice with { KeyVariable = variable });
            }

            hold(provider, key);

            return describe();
        }
    }

    /// <summary>
    /// Creates the model of a run: the provider, with the address and the key of this moment.
    /// </summary>
    /// <returns>The model, the provider that answers it, and what keeps the keys of this moment out of a text that is shown to a user.</returns>
    public RunModel CreateModel()
    {
        lock (gate)
        {
            // A run that works keeps the connection that it started with, so the connections live until the service stops.
            if (!connections.TryGetValue(choice.Address, out var http))
            {
                http = new() { BaseAddress = choice.Address, Timeout = timeout };
                connections.Add(choice.Address, http);
            }

            return new(
                ProviderCatalog.Create(choice.Provider, http, keys.GetValueOrDefault(choice.Provider)?.Value ?? string.Empty),
                $"{choice.Provider} {choice.Address}",
                describe(),
                new(keys.Values.Select(key => key.Value)));
        }
    }

    /// <summary>
    /// Releases the connections to the providers.
    /// </summary>
    public void Dispose()
    {
        lock (gate)
        {
            foreach (var http in connections.Values)
            {
                http.Dispose();
            }

            connections.Clear();
        }
    }

    private static bool isKnown(string provider) => ProviderCatalog.Names.Contains(provider, StringComparer.Ordinal);

    private static string notKnown(string provider) =>
        $"The provider '{provider}' is not known. The providers are {string.Join(", ", ProviderCatalog.Names)}.";

    private static ProtocolException refused(string message) => new(StatusCodes.Status400BadRequest, message);

    private ProviderState describe() => new(choice.Provider, choice.Address.ToString(), keys.GetValueOrDefault(choice.Provider)?.Revision, choice.KeyVariable);

    /// <returns>
    /// The key that a provider has after a request, or <see langword="null"/> when it has none, and the variable that holds it. Without a key
    /// and without a variable in the request, the key stays what it is.
    /// </returns>
    private (string? Key, string? Variable) keyAfter(string provider, string? sent, string? named)
    {
        if (named is not null)
        {
            return (ProviderKey.InVariable(named, environment) ?? throw refused(ProviderKey.ProblemOfVariable(named)), named);
        }

        if (sent is null)
        {
            // A variable belongs to the provider that it was named for.
            return (keys.GetValueOrDefault(provider)?.Value, provider == choice.Provider ? choice.KeyVariable : null);
        }

        var key = sent.Trim();

        // An empty key removes the key of the provider.
        if (key.Length == 0)
        {
            return (null, null);
        }

        return ProviderKey.ProblemOf(key) is { } problem ? throw refused(problem) : (key, null);
    }

    // The choice is written before it takes effect, so a choice that cannot be kept changes nothing.
    private void keep(Choice next)
    {
        File.WriteAllText(file, JsonSerializer.Serialize(new StoredChoice(next.Provider, next.Address.ToString(), next.KeyVariable), ServiceProtocol.Json));
        choice = next;
    }

    private void hold(string provider, string? key)
    {
        if (key is null)
        {
            keys.Remove(provider);
        }
        else if (keys.GetValueOrDefault(provider)?.Value != key)
        {
            // The key that the service has already is no other key, so it keeps its revision, and what a client found out about it still counts.
            keys[provider] = new(key);
        }
    }

    /// <returns>The choice that a client made before, or <see langword="null"/> when none lies in the data directory that can be used.</returns>
    private Choice? read()
    {
        if (!File.Exists(file))
        {
            return null;
        }

        StoredChoice? stored;

        try
        {
            stored = JsonSerializer.Deserialize<StoredChoice>(File.ReadAllText(file), ServiceProtocol.Json);
        }
        catch (JsonException)
        {
            // A file that somebody damaged is no reason for the service not to start. The next choice of a client replaces it.
            return null;
        }

        return stored is not null
            && isKnown(stored.Provider)
            && ProviderAddress.Parse(stored.Address) is { } address
                ? new(stored.Provider, address, stored.KeyVariable)
                : null;
    }

    private sealed record Choice(string Provider, Uri Address, string? KeyVariable);

    private sealed record StoredChoice(string Provider, string Address, string? KeyVariable = null);

    /// <summary>
    /// A key, and what tells it from the keys before and after it. A client sees the revision, so it is chosen at random: one that came from
    /// the key would say something about it.
    /// </summary>
    private sealed class HeldKey(string value)
    {
        public string Value => value;

        public string Revision { get; } = Guid.NewGuid().ToString();
    }
}
