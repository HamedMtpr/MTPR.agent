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
/// The answers of the service replace what is shown. Nothing can be written and no command starts until they are there, so nothing that the
/// user writes is lost with them.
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

    // How many requests are on their way whose answers replace what is shown.
    private int replacing;

    /// <summary>
    /// Initializes the settings.
    /// </summary>
    /// <param name="client">The client of the service.</param>
    /// <param name="requests">The order of the requests of the connection, among them the messages of the chat.</param>
    /// <param name="unreachable">Receives the message of a request that did not reach the service.</param>
    /// <param name="saved">Is called after the settings were saved, because other settings can depend on them.</param>
    /// <param name="before">
    /// The settings that the user had open when the connection before was lost. What he changed there goes on here, with what it is compared
    /// with, until the settings are read; <see langword="null"/> when there are none.
    /// </param>
    public SettingsViewModel(
        AgentServiceClient client,
        RequestSequence requests,
        Action<string> unreachable,
        Func<Task> saved,
        SettingsViewModel? before = null)
        : base(requests, unreachable)
    {
        ArgumentNullException.ThrowIfNull(client);
        ArgumentNullException.ThrowIfNull(saved);

        this.client = client;
        this.saved = saved;
        SaveCommand = new AsyncRelayCommand(saveAsync, canSend);
        TestCommand = new AsyncRelayCommand(testAsync, canSend);
        RemoveKeyCommand = new AsyncRelayCommand(removeKeyAsync, canSend);

        if (before is not null)
        {
            (service, provider, address) = (before.service, before.provider, before.address);
            (key, keyVariable, keyState) = (before.key, before.keyVariable, before.keyState);
            (model, inputPrice, outputPrice, currency) = (before.model, before.inputPrice, before.outputPrice, before.currency);
            (effective, knownModel, knownPrice) = (before.effective, before.knownModel, before.knownPrice);
        }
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
    /// Gets whether a request is on its way whose answer replaces what is shown: a reading, a saving, or the removal of a key. What the user
    /// would write until then would be gone with the answer, so nothing can be written meanwhile. The time that a model takes to answer
    /// a test is no part of it.
    /// </summary>
    public bool IsBusy => replacing > 0;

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
            notifyCommands();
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
    /// <param name="keepsEdits">
    /// Whether what the user changed and did not save stays, as after a lost connection, and only the rest is read. Without it everything is
    /// shown as the service has it.
    /// </param>
    /// <returns>A task that completes when the settings are shown, or when the service refused to give them.</returns>
    public Task LoadAsync(bool keepsEdits = false) =>
        replaceAsync(() => ReadAsync(async () =>
        {
            // The providers of a service do not change while it runs, and a list that is filled again would lose the choice that it shows.
            if (Providers.Count == 0)
            {
                Providers = await client.GetProvidersAsync(CancellationToken.None);

                // A choice that was made in the settings before is one of the list of another service. This list shows it as one of its own.
                provider = Providers.FirstOrDefault(candidate => candidate.Name == provider?.Name) ?? provider;
                OnPropertyChanged(nameof(Provider));
            }

            await showAsync(keepsEdits);
        }));

    // What the service said about the provider that is chosen here; nothing when its runs call another one, or when it said nothing yet.
    private ServiceInfo? known => service?.Provider == provider!.Name ? service : null;

    // The provider and its address are one choice, so another address is a choice of the provider as well.
    private bool isProviderEdited => Address.Trim() != known?.Address;

    // The model is left as it is when the user names none.
    private bool isModelEdited => Model.Trim() is { Length: > 0 } named && named != knownModel;

    // The prices are compared with those of the model that is named, because the user can write them before the name.
    private bool isPriceEdited => (InputPrice, OutputPrice) != priceOf(Model.Trim());

    private bool canSend() => provider is not null && !IsBusy;

    private void notifyCommands()
    {
        SaveCommand.NotifyCanExecuteChanged();
        TestCommand.NotifyCanExecuteChanged();
        RemoveKeyCommand.NotifyCanExecuteChanged();
    }

    /// <summary>
    /// Sends requests whose answers replace what is shown, and lets nothing be written until they are over, whatever becomes of them.
    /// </summary>
    private async Task replaceAsync(Func<Task> request)
    {
        replacing++;
        showBusy();

        try
        {
            await request();
        }
        finally
        {
            replacing--;
            showBusy();
        }
    }

    private void showBusy()
    {
        OnPropertyChanged(nameof(IsBusy));
        notifyCommands();
    }

    private async Task showAsync(bool keepsEdits = false)
    {
        var found = await client.GetServiceAsync(CancellationToken.None);
        var settings = await client.GetSettingsAsync(CancellationToken.None);

        // What the user changed stays together with what it is compared with, so a saving sends the same as before the reading. Both are
        // decided before anything is shown, because what is shown is what they look at.
        var keepsConnection = keepsEdits && provider is not null && (isProviderEdited || enteredKey() is not null);
        var keepsModel = keepsEdits && (isModelEdited || isPriceEdited);

        if (!keepsConnection)
        {
            showProvider(found);
        }
        else if (service?.Provider == found.Provider)
        {
            // A service that was started again does not have the key any more that it held in its memory.
            showKey(service with { KeySet = found.KeySet, KeyVariable = found.KeyVariable, KeyRevision = found.KeyRevision });
        }

        if (!keepsModel)
        {
            effective = settings.Effective ?? settings.Changes;
            knownModel = SettingsJson.TextOf(settings.Effective, "model") ?? string.Empty;
            Model = knownModel;
            showPrice();
        }

        Currency = SettingsJson.CurrencyOf(settings.Effective ?? settings.Changes);
        SettingsProblem = settings.Problem;

        // A test of the connection says as well why the settings cannot be used, so what it found goes with the reason. A price is no part of it.
        change(ref unusable, settings.Effective is null ? settings.Problem : null, nameof(SettingsProblem));

        if (keepsConnection || keepsModel)
        {
            Notice = "What you changed here is kept until you save it or close the settings.";
        }
        else
        {
            savedRevision = revision;
        }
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

    /// <summary>
    /// Shows which key the service has now. A key and a variable that the user entered and did not save stay.
    /// </summary>
    private void showKey(ServiceInfo now)
    {
        var entered = enteredVariable();

        service = now;

        if (entered is null)
        {
            KeyVariable = known?.KeyVariable ?? string.Empty;
        }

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

        // A key that the user entered counts before a variable.
        if (entered.Length > 0)
        {
            return new(Key: entered);
        }

        return enteredVariable() is { } variable ? new(KeyVariable: variable) : null;
    }

    /// <returns>The variable that the user entered; <see langword="null"/> when he entered none.</returns>
    private string? enteredVariable()
    {
        var variable = KeyVariable.Trim();

        // The variable that the service reads already is shown as well, and is nothing that the user entered.
        return variable.Length > 0 && variable != known?.KeyVariable ? variable : null;
    }

    private async Task<bool> saveAsync()
    {
        var before = service;
        var modelBefore = knownModel;
        var owner = Provider!.Name;
        var named = Model.Trim();
        var secret = enteredKey();
        (decimal Input, decimal Output)? price = null;

        // Another client can have chosen a provider, a model or a price meanwhile, so the application sends only what the user changed himself.
        var called = isProviderEdited ? new ProviderRequest(owner, Address, secret?.Key, secret?.KeyVariable) : null;
        var sendsModel = isModelEdited;
        var sendsPrice = isPriceEdited;

        Notice = null;

        // What the service cannot take is said before anything is sent, so that no half of the settings is saved.
        if (sendsPrice && readPrice(out price) is { } wrong)
        {
            Problem = wrong;

            return false;
        }

        var done = false;

        await replaceAsync(async () => done = await ChangeAsync(async () =>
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

            if (sendsModel)
            {
                changes["model"] = named;
            }

            if (sendsPrice)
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
                    || (!sendsModel && knownModel != modelBefore));

            Notice = "The settings are saved. The runs that start from now on use them."
                + (isChangedElsewhere
                    ? " The provider, its address or the model was changed elsewhere meanwhile. What is shown now is what the runs use."
                    : string.Empty);
        }));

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

    private Task removeKeyAsync()
    {
        var owner = Provider!.Name;

        Notice = null;

        return replaceAsync(() => ChangeAsync(async () =>
        {
            await client.ChangeKeyAsync(owner, new(Key: string.Empty), CancellationToken.None);

            // Only the key of the service is another one now. What else the service has to say is shown with the next reading, and what the user
            // wrote stays, also a key that he entered to set it in the place of this one.
            if (service?.Provider == owner)
            {
                showKey(service with { KeySet = false, KeyVariable = null, KeyRevision = null });
            }

            Notice = "The service holds no key for the provider any more.";
        }));
    }
}
