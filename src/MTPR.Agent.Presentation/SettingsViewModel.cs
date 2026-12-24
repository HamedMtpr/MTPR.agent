using System.Globalization;
using System.Runtime.CompilerServices;
using CommunityToolkit.Mvvm.Input;
using MTPR.Agent.Client;

namespace MTPR.Agent.Presentation;

/// <summary>
/// The settings that a user needs before the first run: the provider that the runs call, the address of its service or of a local server,
/// its key, and the model. The service keeps them, so the application holds no setting and no key of its own. The key is sent to the service
/// once and never comes back; the service says only whether it has one. A test sends one short request to the model and says what came back.
/// What it found counts for the settings that it tested and for no others, so it goes as soon as one of them changes.
/// </summary>
public sealed class SettingsViewModel : ServiceViewModel
{
    private readonly AgentServiceClient client;
    private IReadOnlyList<ProviderInfo> providers = [];
    private ProviderInfo? provider;
    private string address = string.Empty;
    private string model = string.Empty;
    private string key = string.Empty;
    private string keyVariable = string.Empty;
    private string keyState = string.Empty;
    private string? settingsProblem;
    private string? notice;
    private string? finding;
    private bool? reached;

    // What the service said about itself last: the provider that its runs call, and whether it has a key for that provider.
    private ServiceInfo? service;

    // Counts the changes of the settings that are shown, and holds the count at which they were the ones of the service.
    private int revision;
    private int savedRevision;

    /// <summary>
    /// Initializes the settings.
    /// </summary>
    /// <param name="client">The client of the service.</param>
    /// <param name="unreachable">Receives the message of a request that did not reach the service.</param>
    public SettingsViewModel(AgentServiceClient client, Action<string> unreachable)
        : base(unreachable)
    {
        ArgumentNullException.ThrowIfNull(client);

        this.client = client;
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
    /// Gets or sets the provider that the runs call. Another provider has another address and another key, so both are set back.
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

            Address = value.Address;
            Key = string.Empty;
            KeyVariable = string.Empty;
            KeyState = stateOfKey(value);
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
        set => change(ref model, value);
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
    /// Gets why the settings of the runs cannot be used, such as a model that is not named; <see langword="null"/> when they can.
    /// </summary>
    public string? SettingsProblem
    {
        get => settingsProblem;
        private set => change(ref settingsProblem, value);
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
        SendAsync(async () =>
        {
            // The providers of a service do not change while it runs, and a list that is filled again would lose the choice that it shows.
            if (Providers.Count == 0)
            {
                Providers = await client.GetProvidersAsync(CancellationToken.None);
            }

            await showAsync();
        });

    private async Task showAsync()
    {
        var found = await client.GetServiceAsync(CancellationToken.None);
        var settings = await client.GetSettingsAsync(CancellationToken.None);
        var called = Providers.First(known => known.Name == found.Provider);

        service = found;
        Provider = called;
        Address = found.Address;
        Model = found.Model ?? string.Empty;
        Key = string.Empty;
        KeyVariable = found.KeyVariable ?? string.Empty;
        KeyState = stateOfKey(called);
        SettingsProblem = settings.Problem;
        savedRevision = revision;
    }

    /// <summary>
    /// Changes something that a test of the connection depends on. What was said about the settings before is not said about the ones that
    /// are shown now, so it goes.
    /// </summary>
    /// <returns>Whether the value is another one than before.</returns>
    private bool change<T>(ref T field, T value, [CallerMemberName] string property = "")
    {
        if (!SetProperty(ref field, value, property))
        {
            return false;
        }

        revision++;
        Notice = null;
        Finding = null;
        Reached = null;

        return true;
    }

    private string stateOfKey(ProviderInfo chosen)
    {
        // The service holds a key for every provider that got one, and it says it only about the provider that its runs call.
        if (chosen.Name != service?.Provider)
        {
            return "The service says whether it has a key for this provider after the settings are saved.";
        }

        return (service.KeySet ? "A key is set." : "No key is set.")
            + (service.KeyVariable is { } variable ? $" The service reads it from its environment variable {variable}." : string.Empty);
    }

    private Task<bool> saveAsync()
    {
        Notice = null;

        return SendAsync(async () =>
        {
            // A key that the user entered counts before a variable. Without either, the service keeps the key that it has.
            var entered = Key.Trim();
            var variable = KeyVariable.Trim();

            await client.ChangeProviderAsync(
                new(
                    Provider!.Name,
                    Address,
                    entered.Length > 0 ? entered : null,
                    entered.Length == 0 && variable.Length > 0 ? variable : null),
                CancellationToken.None);

            // The model is one of the settings of the runs, which the service keeps apart from the provider.
            if (Model.Trim() is { Length: > 0 } named)
            {
                var changes = (await client.GetSettingsAsync(CancellationToken.None)).Changes;

                changes["model"] = named;
                await client.ChangeSettingsAsync(changes, CancellationToken.None);
            }

            await showAsync();
            Notice = "The settings are saved. The runs that start from now on use them.";
        });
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

            // A model can take its time to answer, and the user can change the settings meanwhile.
            if (revision != tested)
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
        Notice = null;

        return SendAsync(async () =>
        {
            await client.ChangeProviderAsync(new(Provider!.Name, Address, Key: string.Empty), CancellationToken.None);
            await showAsync();
            Notice = "The service holds no key for the provider any more.";
        });
    }
}
