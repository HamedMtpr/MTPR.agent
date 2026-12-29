using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;
using CommunityToolkit.Mvvm.Input;
using MTPR.Agent.Client;

namespace MTPR.Agent.Presentation;

/// <summary>
/// The settings that a user needs before the first run: the provider that the runs call, the address of its service or of a local server,
/// its key, the model, and the price of its tokens, without which the cost of a run is not known. The service keeps them, so the application
/// holds no setting and no key of its own. It sends only what the user changed, compared with what the service said last, so everything else
/// stays as it is, also when another client changed it after the application read it. The provider and its address are one choice, and
/// a key and a price are sent with the name of the provider and of the model that they are for, so neither reaches another one.
/// The key is sent to the service once and never comes back; the service says only whether it has one, and whether it is another one than before.
/// A test sends one short request to the model and says what came back. What it found counts for the settings that it tested and for no
/// others, so it goes as soon as one of them changes.
/// </summary>
public sealed class SettingsViewModel : ServiceViewModel
{
    private readonly AgentServiceClient client;
    private readonly Func<Task> saved;
    private IReadOnlyList<ProviderInfo> providers = [];
    private ProviderInfo? provider;
    private string address = string.Empty;
    private string model = string.Empty;
    private string key = string.Empty;
    private string keyVariable = string.Empty;
    private string keyState = string.Empty;
    private string inputPrice = string.Empty;
    private string outputPrice = string.Empty;
    private string currency = string.Empty;
    private string? settingsProblem;
    private string? unusable;
    private string? notice;
    private string? finding;
    private bool? reached;

    // What the service said about itself last: the provider that its runs call, its address, and which key it has for that provider.
    private ServiceInfo? service;

    // The settings that the runs read, and the model and the texts of its prices that come from them. What is shown otherwise is what the user wrote.
    private JsonObject effective = [];
    private string knownModel = string.Empty;
    private (string Input, string Output) knownPrice = (string.Empty, string.Empty);

    // Counts the changes of the settings that are shown, and holds the count at which they were the ones of the service.
    private int revision;
    private int savedRevision;

    /// <summary>
    /// Initializes the settings.
    /// </summary>
    /// <param name="client">The client of the service.</param>
    /// <param name="requests">The order of the requests of the connection, among them the messages of the chat.</param>
    /// <param name="unreachable">Receives the message of a request that did not reach the service.</param>
    /// <param name="saved">Is called after the settings were saved, because other settings can depend on them.</param>
    public SettingsViewModel(AgentServiceClient client, RequestSequence requests, Action<string> unreachable, Func<Task> saved)
        : base(requests, unreachable)
    {
        ArgumentNullException.ThrowIfNull(client);
        ArgumentNullException.ThrowIfNull(saved);

        this.client = client;
        this.saved = saved;
        SaveCommand = new AsyncRelayCommand(saveAsync, () => provider is not null);
        TestCommand = new AsyncRelayCommand(testAsync, () => provider is not null);
        RemoveKeyCommand = new AsyncRelayCommand(removeKeyAsync, () => provider is not null);
    }

    /// <summary>
    /// Gets the command that sends the settings to the service, for the runs that start from then on.
    /// </summary>
    public IAsyncRelayCommand SaveCommand { get; }

    /// <summary>
    /// Gets the command that saves the settings and then checks the connection to the provider with one short request to the model.
    /// A provider that charges for its answers charges for this one as well.
    /// </summary>
    public IAsyncRelayCommand TestCommand { get; }

    /// <summary>
    /// Gets the command that makes the service forget the key of the provider.
    /// </summary>
    public IAsyncRelayCommand RemoveKeyCommand { get; }

    /// <summary>
    /// Gets the providers that the service can call.
    /// </summary>
    public IReadOnlyList<ProviderInfo> Providers
    {
        get => providers;
        private set => SetProperty(ref providers, value);
    }

    /// <summary>
    /// Gets or sets the provider that the runs call. Another provider has another address and another key, so both are set back: to what the
    /// service has for the provider that its runs call, and to the address of the provider itself for the others.
    /// </summary>
    public ProviderInfo? Provider
    {
        get => provider;
        set
        {
            // A list that is filled again shows no choice for a moment, which is no choice of the user.
            if (value is null || !change(ref provider, value))
            {
                return;
            }

            showConnection();
            SaveCommand.NotifyCanExecuteChanged();
            TestCommand.NotifyCanExecuteChanged();
            RemoveKeyCommand.NotifyCanExecuteChanged();
        }
    }

    /// <summary>
    /// Gets or sets the address of the service of the provider, of a local server, or of the provider simulator that stands in for them.
    /// </summary>
    public string Address
    {
        get => address;
        set => change(ref address, value);
    }

    /// <summary>
    /// Gets or sets the model that the runs call.
    /// </summary>
    public string Model
    {
        get => model;
        set
        {
            // The prices belong to the model, so another model has others, unless the user wrote them already.
            if (change(ref model, value) && !arePricesEdited())
            {
                showPrice();
            }
        }
    }

    /// <summary>
    /// Gets or sets the price of a million tokens of the requests, as the user writes it; empty when no price is known. A price is no part
    /// of the connection, so a test counts also after the price changed.
    /// </summary>
    public string InputPrice
    {
        get => inputPrice;
        set => changePrice(ref inputPrice, value);
    }

    /// <summary>
    /// Gets or sets the price of a million tokens of the answers, as the user writes it; empty when no price is known.
    /// </summary>
    public string OutputPrice
    {
        get => outputPrice;
        set => changePrice(ref outputPrice, value);
    }

    /// <summary>
    /// Gets the currency of the prices.
    /// </summary>
    public string Currency
    {
        get => currency;
        private set => SetProperty(ref currency, value);
    }

    /// <summary>
    /// Gets or sets a key that the user enters. It is sent to the service with the settings and then cleared; the service holds it
    /// in its memory until it stops.
    /// </summary>
    public string Key
    {
        get => key;
        set => change(ref key, value);
    }

    /// <summary>
    /// Gets or sets the environment variable of the service that holds the key, in place of a key that the user enters.
    /// </summary>
    public string KeyVariable
    {
        get => keyVariable;
        set => change(ref keyVariable, value);
    }

    /// <summary>
    /// Gets whether the service has a key for the provider, and where it reads it. The service says it about the provider that its runs call,
    /// so for another provider it is known only after the settings are saved.
    /// </summary>
    public string KeyState
    {
        get => keyState;
        private set => change(ref keyState, value);
    }

    /// <summary>
    /// Gets why no run starts with the settings of the runs, such as a model that is not named, or a limit of the cost without the price
    /// of the model; <see langword="null"/> when nothing is wrong with them.
    /// </summary>
    public string? SettingsProblem
    {
        get => settingsProblem;
        private set => SetProperty(ref settingsProblem, value);
    }

    /// <summary>
    /// Gets what the last command did; <see langword="null"/> when it did nothing worth a word, and after a change of the settings.
    /// </summary>
    public string? Notice
    {
        get => notice;
        private set => SetProperty(ref notice, value);
    }

    /// <summary>
    /// Gets what the last test of the connection found; <see langword="null"/> before the first test, and after a change of the settings
    /// that it tested.
    /// </summary>
    public string? Finding
    {
        get => finding;
        private set => SetProperty(ref finding, value);
    }

    /// <summary>
    /// Gets whether the model answered the last test of the connection; <see langword="null"/> before the first test, and after a change
    /// of the settings that it tested.
    /// </summary>
    public bool? Reached
    {
        get => reached;
        private set => SetProperty(ref reached, value);
    }

    /// <summary>
    /// Reads the settings from the service.
    /// </summary>
    /// <returns>A task that completes when the settings are shown, or when the service refused to give them.</returns>
    public Task LoadAsync() =>
        ReadAsync(async () =>
        {
            // The providers of a service do not change while it runs, and a list that is filled again would lose the choice that it shows.
            if (Providers.Count == 0)
            {
                Providers = await client.GetProvidersAsync(CancellationToken.None);
            }

            await showAsync();
        });

    // What the service said about the provider that is chosen here; nothing when its runs call another one, or when it said nothing yet.
    private ServiceInfo? known => service?.Provider == provider!.Name ? service : null;

    private async Task showAsync()
    {
        var found = await client.GetServiceAsync(CancellationToken.None);
        var settings = await client.GetSettingsAsync(CancellationToken.None);

        showProvider(found);
        effective = settings.Effective ?? settings.Changes;
        knownModel = SettingsJson.TextOf(settings.Effective, "model") ?? string.Empty;
        Model = knownModel;
        Currency = SettingsJson.CurrencyOf(effective);
        showPrice();
        SettingsProblem = settings.Problem;

        // A test of the connection says as well why the settings cannot be used, so what it found goes with the reason. A price is no part of it.
        change(ref unusable, settings.Effective is null ? settings.Problem : null, nameof(SettingsProblem));
        savedRevision = revision;
    }

    private void showProvider(ServiceInfo found)
    {
        // A key in the place of another one looks the same here, and only the service knows that it is another one. A service of an earlier
        // version does not say it, so nobody knows whether a test before was about the key that it has now.
        var isKeyAnotherOne = found.KeyRevision != service?.KeyRevision || found is { KeySet: true, KeyRevision: null };

        service = found;
        Provider = Providers.First(candidate => candidate.Name == found.Provider);
        showConnection();

        if (isKeyAnotherOne)
        {
            forget();
        }
    }

    private void showConnection()
    {
        Address = known?.Address ?? provider!.Address;
        Key = string.Empty;
        KeyVariable = known?.KeyVariable ?? string.Empty;
        KeyState = stateOfKey();
    }

    private void showPrice()
    {
        knownPrice = priceOf(Model.Trim());
        (InputPrice, OutputPrice) = knownPrice;
    }

    /// <returns>The texts of the price that a model has in the settings of the runs; empty ones when no price is known.</returns>
    private (string Input, string Output) priceOf(string named) =>
        SettingsJson.PriceOf(effective, named) is { } price
            ? (NumberText.Of(price.Input), NumberText.Of(price.Output))
            : (string.Empty, string.Empty);

    private bool arePricesEdited() => (inputPrice, outputPrice) != knownPrice;

    private void changePrice(ref string field, string value, [CallerMemberName] string property = "")
    {
        if (SetProperty(ref field, value, property))
        {
            Notice = null;
        }
    }

    /// <returns>What is wrong with the prices that the user wrote; <see langword="null"/> when nothing is.</returns>
    private string? readPrice(out (decimal Input, decimal Output)? price)
    {
        price = null;

        if (Model.Trim().Length == 0)
        {
            return "Name the model that the prices are for.";
        }

        if (string.IsNullOrWhiteSpace(inputPrice) && string.IsNullOrWhiteSpace(outputPrice))
        {
            return null;
        }

        if (!NumberText.TryRead(inputPrice, out var input) || !NumberText.TryRead(outputPrice, out var output))
        {
            return "The price of a model is two numbers with a decimal point, such as 0.14 and 0.55. Both fields are empty when the price is not known.";
        }

        price = (input, output);

        return null;
    }

    /// <summary>
    /// Changes something that a test of the connection depends on.
    /// </summary>
    /// <returns>Whether the value is another one than before.</returns>
    private bool change<T>(ref T field, T value, [CallerMemberName] string property = "")
    {
        if (!SetProperty(ref field, value, property))
        {
            return false;
        }

        forget();

        return true;
    }

    // What was said about the settings before is not said about the ones that are shown now, so it goes.
    private void forget()
    {
        revision++;
        Notice = null;
        Finding = null;
        Reached = null;
    }

    private string stateOfKey()
    {
        // The service holds a key for every provider that got one, and it says it only about the provider that its runs call.
        if (known is not { } called)
        {
            return "The service says whether it has a key for this provider after the settings are saved.";
        }

        return (called.KeySet ? "A key is set." : "No key is set.")
            + (called.KeyVariable is { } variable ? $" The service reads it from its environment variable {variable}." : string.Empty);
    }

    /// <returns>The key or the variable that the user entered; <see langword="null"/> when the service keeps the key that it has.</returns>
    private KeyRequest? enteredKey()
    {
        var entered = Key.Trim();
        var variable = KeyVariable.Trim();

        // A key that the user entered counts before a variable.
        if (entered.Length > 0)
        {
            return new(Key: entered);
        }

        // The variable that the service reads already is shown as well, and is nothing that the user entered.
        return variable.Length > 0 && variable != known?.KeyVariable ? new(KeyVariable: variable) : null;
    }

    private async Task<bool> saveAsync()
    {
        var before = service;
        var modelBefore = knownModel;
        var owner = Provider!.Name;
        var named = Model.Trim();
        var secret = enteredKey();
        (decimal Input, decimal Output)? price = null;

        // The provider and its address are one choice. Another client can have made one meanwhile, so the application sends it only when the user did.
        var called = Address.Trim() == known?.Address ? null : new ProviderRequest(owner, Address, secret?.Key, secret?.KeyVariable);

        // The model is left as it is when the user names none. The prices are compared with those of the model that is named, because the user
        // can write them before the name.
        var isModelEdited = named.Length > 0 && named != knownModel;
        var isPriceEdited = (InputPrice, OutputPrice) != priceOf(named);

        Notice = null;

        // What the service cannot take is said before anything is sent, so that no half of the settings is saved.
        if (isPriceEdited && readPrice(out price) is { } wrong)
        {
            Problem = wrong;

            return false;
        }

        var done = await ChangeAsync(async () =>
        {
            // What the service took is shown at once, so it is not sent again when the service refuses what comes after it.
            if (called is not null)
            {
                showProvider(await client.ChangeProviderAsync(called, CancellationToken.None));
            }
            else if (secret is not null)
            {
                showProvider(await client.ChangeKeyAsync(owner, secret, CancellationToken.None));
            }

            // The model and the prices are settings of the runs, which the service keeps apart from the provider.
            JsonObject changes = [];

            if (isModelEdited)
            {
                changes["model"] = named;
            }

            if (isPriceEdited)
            {
                SettingsJson.ChangePrice(changes, (await client.GetSettingsAsync(CancellationToken.None)).Changes, named, price);
            }

            if (changes.Count > 0)
            {
                await client.UpdateSettingsAsync(changes, CancellationToken.None);
            }

            await showAsync();

            // What the user left as it was can show something else now, because another client changed it.
            var isChangedElsewhere = before is not null
                && ((called is null && (service!.Provider, service.Address) != (before.Provider, before.Address))
                    || (!isModelEdited && knownModel != modelBefore));

            Notice = "The settings are saved. The runs that start from now on use them."
                + (isChangedElsewhere
                    ? " The provider, its address or the model was changed elsewhere meanwhile. What is shown now is what the runs use."
                    : string.Empty);
        });

        // What depends on the settings reads them in its own turn, so it is told after this one.
        if (done)
        {
            await saved();
        }

        return done;
    }

    private async Task testAsync()
    {
        Finding = null;
        Reached = null;

        if (!await saveAsync())
        {
            return;
        }

        var tested = savedRevision;

        await SendAsync(async () =>
        {
            var check = await client.CheckProviderAsync(CancellationToken.None);
            var now = await client.GetServiceAsync(CancellationToken.None);
            var shown = (service!.Provider, service.Address, knownModel, service.KeySet, service.KeyRevision);

            // A model can take its time to answer, and the user can change the settings meanwhile. So can another client, before the service sends
            // the request of the test, which then is about other settings than the ones that are shown, or after it.
            if (revision != tested
                || (check.Provider, check.Address, check.Model ?? string.Empty, check.KeySet, check.KeyRevision) != shown
                || (now.Provider, now.Address, now.Model ?? string.Empty, now.KeySet, now.KeyRevision) != shown)
            {
                Notice = "The settings were changed while the test ran, so what it found does not count for them.";

                return;
            }

            Reached = check.Succeeded;
            Finding = string.Create(CultureInfo.InvariantCulture, $"{check.Finding} ({check.Seconds:0.0} s)");
        });
    }

    private Task<bool> removeKeyAsync()
    {
        var owner = Provider!.Name;

        Notice = null;

        return ChangeAsync(async () =>
        {
            await client.ChangeKeyAsync(owner, new(Key: string.Empty), CancellationToken.None);

            // Only the key is another one now. What else the service has to say is shown with the next reading, and what the user wrote stays.
            if (service?.Provider == owner)
            {
                service = service with { KeySet = false, KeyVariable = null, KeyRevision = null };
            }

            // The user can choose another provider while the request is on its way, and what is shown then is about the key of that one.
            if (Provider!.Name == owner)
            {
                Key = string.Empty;
                KeyVariable = string.Empty;
                KeyState = stateOfKey();
            }

            Notice = "The service holds no key for the provider any more.";
        });
    }
}
