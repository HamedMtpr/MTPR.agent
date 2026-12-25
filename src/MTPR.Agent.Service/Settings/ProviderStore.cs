using System.Text.Json;
using Microsoft.AspNetCore.Http;
using MTPR.Agent.Client;
using MTPR.Agent.Core.Security;
using MTPR.Agent.Hosting;
using MTPR.Agent.Service.Protocol;

namespace MTPR.Agent.Service.Settings;

/// <summary>
/// The provider that the runs of a service call: its name, its address and its key. A service that is started with a provider, an address
/// or a key calls that provider. A service that is started without them calls the provider that a client chose before, which lies in the
/// data directory, and the first provider of the agent when no client chose one. A client changes the choice while the service runs,
/// for the runs that start from then on. A key that a client sends is held in the memory of the service until it stops, and is written
/// nowhere; a client can name an environment variable of the service that holds the key instead, and the name of the variable is kept.
/// </summary>
internal sealed class ProviderStore : IDisposable
{
    // The runs learn a key that a client sent as the value of a variable with this beginning, whose name says that its value is a secret.
    private const string keyVariablePrefix = "MTPR_SERVICE_KEY_";

    private readonly Lock gate = new();
    private readonly string file;
    private readonly IReadOnlyDictionary<string, string> environment;
    private readonly TimeSpan timeout;
    private readonly Dictionary<string, string> keys = new(StringComparer.Ordinal);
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
                keys[provider] = options.Key;
            }

            return;
        }

        choice = read() ?? new(ProviderCatalog.Default, new(ProviderCatalog.AddressOf(ProviderCatalog.Default)), null);

        // A variable that holds no key any more leaves the provider without a key, and the service says so when it describes itself.
        if (choice.KeyVariable is { } variable && ProviderKey.InVariable(variable, environment) is { } key)
        {
            keys[choice.Provider] = key;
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
                    variables[keyVariablePrefix + provider.ToUpperInvariant().Replace('-', '_')] = key;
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
        if (!ProviderCatalog.Names.Contains(request.Provider, StringComparer.Ordinal))
        {
            throw refused($"The provider '{request.Provider}' is not known. The providers are {string.Join(", ", ProviderCatalog.Names)}.");
        }

        if (request.Key is not null && request.KeyVariable is not null)
        {
            throw refused("A request names the key of a provider or the environment variable that holds it, not both.");
        }

        var address = string.IsNullOrWhiteSpace(request.Address)
            ? new(ProviderCatalog.AddressOf(request.Provider))
            : ProviderAddress.Parse(request.Address.Trim()) ?? throw refused(ProviderAddress.ProblemOf(request.Address));

        lock (gate)
        {
            // Without a key and without a variable the key of the provider stays what it is. A variable belongs to the provider that it was named for.
            var variable = request.Provider == choice.Provider ? choice.KeyVariable : null;
            var key = keys.GetValueOrDefault(request.Provider);

            if (request.KeyVariable is { } named)
            {
                key = ProviderKey.InVariable(named, environment) ?? throw refused(ProviderKey.ProblemOfVariable(named));
                variable = named;
            }
            else if (request.Key?.Trim() is { } sent)
            {
                // An empty key removes the key of the provider.
                key = sent.Length == 0 ? null : ProviderKey.ProblemOf(sent) is { } problem ? throw refused(problem) : sent;
                variable = null;
            }

            // The choice is written before it takes effect, so a choice that cannot be kept changes nothing.
            Choice next = new(request.Provider, address, variable);

            File.WriteAllText(file, JsonSerializer.Serialize(new StoredChoice(next.Provider, next.Address.ToString(), next.KeyVariable), ServiceProtocol.Json));
            choice = next;

            if (key is null)
            {
                keys.Remove(request.Provider);
            }
            else
            {
                keys[request.Provider] = key;
            }

            return describe();
        }
    }

    /// <summary>
    /// Removes the keys of the providers from a text that is shown to a user.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The text without the keys.</returns>
    public string Redact(string text)
    {
        lock (gate)
        {
            return new SecretRedactor(keys.Values).Redact(text);
        }
    }

    /// <summary>
    /// Creates the model of a run: the provider, with the address and the key of this moment.
    /// </summary>
    /// <returns>The model, and the provider that answers it.</returns>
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

            return new(ProviderCatalog.Create(choice.Provider, http, keys.GetValueOrDefault(choice.Provider, string.Empty)), $"{choice.Provider} {choice.Address}");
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

    private static ProtocolException refused(string message) => new(StatusCodes.Status400BadRequest, message);

    private ProviderState describe() => new(choice.Provider, choice.Address.ToString(), keys.ContainsKey(choice.Provider), choice.KeyVariable);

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
            && ProviderCatalog.Names.Contains(stored.Provider, StringComparer.Ordinal)
            && ProviderAddress.Parse(stored.Address) is { } address
                ? new(stored.Provider, address, stored.KeyVariable)
                : null;
    }

    private sealed record Choice(string Provider, Uri Address, string? KeyVariable);

    private sealed record StoredChoice(string Provider, string Address, string? KeyVariable = null);
}
