using System.Text.Json.Nodes;
using CommunityToolkit.Mvvm.Input;
using MTPR.Agent.Client;

namespace MTPR.Agent.Presentation.Chat;

/// <summary>
/// The settings that a session has for itself: how the agent asks for the approval of the user, and what the answer to one message may use.
/// They count for the runs that start after the change, and only in this session; what the session does not set is the setting of the
/// service. The service keeps them, so the application holds none of its own. It sends only what the user changes, so what another client
/// changed in the same session stays.
/// </summary>
public sealed class SessionSettingsViewModel : ServiceViewModel
{
    private const string limits = "limits";
    private const decimal secondsOfMinute = 60;

    private static readonly string[] mode = ["permissions", "mode"];

    private readonly AgentServiceClient client;
    private readonly string session;
    private readonly LimitViewModel cost = new("maxCost", "Cost", string.Empty, isWhole: false);
    private IReadOnlyList<PermissionChoice> permissions = [];
    private PermissionChoice? permission;
    private string summary = string.Empty;
    private string? settingsProblem;
    private string? notice;
    private bool isOpen;

    // What the service said last. A choice that it refuses is set back to it.
    private SettingsInfo? inherited;
    private SettingsInfo? own;

    /// <summary>
    /// Initializes the settings.
    /// </summary>
    /// <param name="client">The client of the service.</param>
    /// <param name="session">The session.</param>
    /// <param name="requests">The order of the requests of the connection, among them the messages of the session.</param>
    /// <param name="unreachable">Receives the message of a request that did not reach the service.</param>
    public SessionSettingsViewModel(AgentServiceClient client, string session, RequestSequence requests, Action<string> unreachable)
        : base(requests, unreachable)
    {
        ArgumentNullException.ThrowIfNull(client);
        ArgumentException.ThrowIfNullOrWhiteSpace(session);

        this.client = client;
        this.session = session;
        Limits =
        [
            cost,
            new("maxDurationSeconds", "Time", "minutes", secondsOfMinute, isWhole: false),
            new("maxModelCalls", "Model calls", string.Empty),
            new("maxToolCalls", "Tool calls", string.Empty),
            new("maxTotalTokens", "Tokens", string.Empty),
        ];
        ChooseCommand = new AsyncRelayCommand<PermissionChoice>(chooseAsync, AsyncRelayCommandOptions.AllowConcurrentExecutions);
        ApplyCommand = new AsyncRelayCommand(applyAsync);
        ToggleCommand = new AsyncRelayCommand(toggleAsync);
    }

    /// <summary>
    /// Gets the command that sends a choice of <see cref="Permission"/> to the service.
    /// </summary>
    public IAsyncRelayCommand<PermissionChoice> ChooseCommand { get; }

    /// <summary>
    /// Gets the command that sends the limits to the service.
    /// </summary>
    public IAsyncRelayCommand ApplyCommand { get; }

    /// <summary>
    /// Gets the command that shows the limits for editing, or hides them.
    /// </summary>
    public IAsyncRelayCommand ToggleCommand { get; }

    /// <summary>
    /// Gets the ways in which the agent can ask for the approval of the user.
    /// </summary>
    public IReadOnlyList<PermissionChoice> Permissions
    {
        get => permissions;
        private set => SetProperty(ref permissions, value);
    }

    /// <summary>
    /// Gets or sets the way in which the agent asks. A choice is sent to the service at once.
    /// </summary>
    public PermissionChoice? Permission
    {
        get => permission;
        set
        {
            // A list that is filled again shows no choice for a moment, which is no choice of the user.
            if (value is not null && SetProperty(ref permission, value))
            {
                ChooseCommand.Execute(value);
            }
        }
    }

    /// <summary>
    /// Gets the limits of the answer to one message.
    /// </summary>
    public IReadOnlyList<LimitViewModel> Limits { get; }

    /// <summary>
    /// Gets the limits that hold now, such as <c>0.5 USD, 30 minutes</c>, or that there are none.
    /// </summary>
    public string Summary
    {
        get => summary;
        private set => SetProperty(ref summary, value);
    }

    /// <summary>
    /// Gets a value indicating whether the limits are shown for editing.
    /// </summary>
    public bool IsOpen
    {
        get => isOpen;
        private set => SetProperty(ref isOpen, value);
    }

    /// <summary>
    /// Gets why no run can start with the settings, such as a limit of the cost for a model whose price is not known; <see langword="null"/>
    /// when runs can.
    /// </summary>
    public string? SettingsProblem
    {
        get => settingsProblem;
        private set => SetProperty(ref settingsProblem, value);
    }

    /// <summary>
    /// Gets what the last command did; <see langword="null"/> when it did nothing worth a word.
    /// </summary>
    public string? Notice
    {
        get => notice;
        private set => SetProperty(ref notice, value);
    }

    /// <summary>
    /// Reads the settings from the service. What the user is writing stays.
    /// </summary>
    /// <returns>A task that completes when the settings are shown, or when the service refused to give them.</returns>
    public Task LoadAsync() =>
        ReadAsync(async () =>
        {
            var service = await client.GetSettingsAsync(CancellationToken.None);

            show(service, await client.GetSessionSettingsAsync(session, CancellationToken.None));
        });

    private async Task toggleAsync()
    {
        IsOpen = !isOpen;
        Notice = null;

        // Another client can have changed the settings since the application read them.
        if (isOpen)
        {
            await LoadAsync();
        }
    }

    private async Task chooseAsync(PermissionChoice? choice)
    {
        JsonObject changes = [];

        Notice = null;
        SettingsJson.Change(changes, choice!.Name, mode);

        if (!await changeAsync(changes))
        {
            showPermission();
        }
    }

    private async Task applyAsync()
    {
        List<(LimitViewModel Limit, string Text)> edited = [];
        JsonObject changes = [];

        Notice = null;

        foreach (var limit in Limits.Where(limit => limit.IsEdited))
        {
            if (limit.Read(out var value) is { } wrong)
            {
                Problem = wrong;

                return;
            }

            edited.Add((limit, limit.Text));
            SettingsJson.Change(changes, value, limits, limit.Name);
        }

        if (await changeAsync(changes, () => edited.ForEach(entry => entry.Limit.Settle(entry.Text))))
        {
            Notice = "The limits are saved. They count from the next message on.";
        }
    }

    /// <returns>Whether the service confirmed the change. What it neither refused nor confirmed can be in the session all the same.</returns>
    private Task<bool> changeAsync(JsonObject changes, Action? changed = null) =>
        Requests.ChangeAsync(async () =>
        {
            SettingsInfo service = null!;

            // Only the second request changes something, so only a missing answer to that one leaves open whether the session has the change.
            var isConfirmed = await SendAsync(async () => service = await client.GetSettingsAsync(CancellationToken.None))
                && await SendAsync(
                    async () =>
                    {
                        var answer = await client.UpdateSessionSettingsAsync(session, changes, CancellationToken.None);

                        changed?.Invoke();
                        show(service, answer);
                    },
                    "The service may have taken the change all the same. Connect again or open the folder again to see what it has.");

            return isConfirmed ? null : Problem;
        });

    private void show(SettingsInfo service, SettingsInfo answer)
    {
        inherited = service;
        own = answer;
        SettingsProblem = answer.Problem;
        cost.Unit = SettingsJson.CurrencyOf(effectOf(service));
        showPermission();

        List<string> words = [];

        foreach (var limit in Limits)
        {
            limit.Show(SettingsJson.NumberOf(answer.Changes, limits, limit.Name), SettingsJson.NumberOf(effectOf(service), limits, limit.Name));

            if (SettingsJson.NumberOf(effectOf(answer), limits, limit.Name) is { } holds)
            {
                words.Add(limit.Describe(holds));
            }
        }

        Summary = words.Count > 0 ? string.Join(", ", words) : "No limits";
    }

    private void showPermission()
    {
        var chosen = modeOf(own);
        var choices = PermissionChoice.For(modeOf(inherited), chosen);

        // A list that is filled again loses the choice that it shows, so it is filled only when it changes.
        if (!choices.SequenceEqual(permissions))
        {
            Permissions = choices;
        }

        permission = choices.First(choice => choice.Name == chosen);
        OnPropertyChanged(nameof(Permission));
    }

    private static string modeOf(SettingsInfo? settings) =>
        (settings is null ? null : SettingsJson.TextOf(effectOf(settings), mode)) ?? PermissionChoice.Default;

    // Settings that cannot be used have no effect, and the changes are then all that is known of them.
    private static JsonObject effectOf(SettingsInfo settings) => settings.Effective ?? settings.Changes;
}
