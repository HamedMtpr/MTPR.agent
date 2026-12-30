using System.Collections.ObjectModel;
using System.Net;
using CommunityToolkit.Mvvm.Input;
using MTPR.Agent.Client;
using MTPR.Agent.Presentation.Formatting;

namespace MTPR.Agent.Presentation.Chat;

/// <summary>
/// The chat with the agent about the workspace of a session. The user sends a message, and the agent answers it with a run that knows the
/// messages before it. While the run works, the chat shows every step of it as the service reports it: the calls of its tools with their
/// results, the changes of files as differences, and the requests for approval, which the user answers here. When the run ended, its answer
/// stands below its steps, with the files that it changed and what it cost. The chat counts nothing by itself: it shows the counts of the
/// agent, which are the ones that the run reports at its end.
/// The service keeps the conversation and not the chat, so a chat that follows the session again shows all of it again, and what another
/// client started in the session is shown as well.
/// </summary>
public sealed class ChatViewModel : ServiceViewModel, IAsyncDisposable
{
    private readonly AgentServiceClient client;
    private CancellationTokenSource? following;
    private Task followed = Task.CompletedTask;
    private Task leaving = Task.CompletedTask;
    private int lastChange;
    private string? session;
    private string? activeRun;
    private bool starting;
    private bool stopping;
    private int? conversation;
    private ConversationTotal total = new();
    private int droppedTurns;
    private string? workspace;
    private string messageText = string.Empty;
    private bool startsConversation;
    private string activity = string.Empty;
    private int iteration;
    private int modelCalls;
    private int toolCalls;
    private int denials;
    private int retries;
    private SessionSettingsViewModel? settings;

    /// <summary>
    /// Initializes the chat.
    /// </summary>
    /// <param name="client">The client of the service.</param>
    /// <param name="requests">The order of the requests of the connection, among them the changes of the settings.</param>
    /// <param name="unreachable">Receives the message of a request that did not reach the service.</param>
    public ChatViewModel(AgentServiceClient client, RequestSequence requests, Action<string> unreachable)
        : base(requests, unreachable)
    {
        ArgumentNullException.ThrowIfNull(client);

        this.client = client;
        SendCommand = new AsyncRelayCommand(sendAsync, () => session is not null && !IsRunning && !string.IsNullOrWhiteSpace(messageText));
        StopCommand = new AsyncRelayCommand(stopAsync, () => activeRun is not null && !stopping);
    }

    /// <summary>
    /// Gets the messages of the session with their answers, the first one first.
    /// </summary>
    public ObservableCollection<TurnViewModel> Turns { get; } = [];

    /// <summary>
    /// Gets the requests for approval that wait for an answer.
    /// </summary>
    public ObservableCollection<ApprovalViewModel> Approvals { get; } = [];

    /// <summary>
    /// Gets the command that sends the message.
    /// </summary>
    public IAsyncRelayCommand SendCommand { get; }

    /// <summary>
    /// Gets the command that stops the run that works. The run ends as cancelled at the next step of the agent.
    /// </summary>
    public IAsyncRelayCommand StopCommand { get; }

    /// <summary>
    /// Gets the workspace of the session; <see langword="null"/> while no session is followed.
    /// </summary>
    public string? Workspace
    {
        get => workspace;
        private set => SetProperty(ref workspace, value);
    }

    /// <summary>
    /// Gets what the user can do when there is no message to show yet; empty when there is one.
    /// </summary>
    public string Hint =>
        (workspace, Turns.Count) switch
        {
            (_, > 0) => string.Empty,
            (null, _) => "Open the folder of a repository to talk with the agent about its code.",
            _ => "Ask the agent something about the code, or tell it what to change. It keeps what was said before in mind until you start a new conversation.",
        };

    /// <summary>
    /// Gets how many messages at the beginning of the chat are left out, because there are too many to show them all; empty when none are.
    /// </summary>
    public string DroppedTurns => droppedTurns == 0 ? string.Empty : $"{Wording.Count(droppedTurns, "earlier message")} left out.";

    /// <summary>
    /// Gets or sets the message, as the user writes it.
    /// </summary>
    public string MessageText
    {
        get => messageText;
        set
        {
            SetProperty(ref messageText, value);
            OnPropertyChanged(nameof(IsMessageRightToLeft));
            SendCommand.NotifyCanExecuteChanged();
        }
    }

    /// <summary>
    /// Gets a value indicating whether the message is written from right to left.
    /// </summary>
    public bool IsMessageRightToLeft => ReadingDirection.IsRightToLeft(messageText);

    /// <summary>
    /// Gets or sets a value indicating whether the next message starts a new conversation, whose runs know nothing of the messages before it.
    /// </summary>
    public bool StartsConversation
    {
        get => startsConversation;
        set => SetProperty(ref startsConversation, value);
    }

    /// <summary>
    /// Gets a value indicating whether there is a conversation that the next message would go on with.
    /// </summary>
    public bool HasConversation => conversation is not null;

    /// <summary>
    /// Gets how many messages the conversation has and what they cost, such as <c>3 messages, 0.0123 USD</c>; empty before the first one.
    /// </summary>
    public string Total => total.ToString();

    /// <summary>
    /// Gets a value indicating whether a run works in the session, or is about to.
    /// </summary>
    public bool IsRunning => starting || activeRun is not null;

    /// <summary>
    /// Gets what the run does at this moment, in a few words.
    /// </summary>
    public string Activity
    {
        get => activity;
        private set => SetProperty(ref activity, value);
    }

    /// <summary>
    /// Gets the iteration of the loop of the agent that the run is in.
    /// </summary>
    public int Iteration
    {
        get => iteration;
        private set => SetProperty(ref iteration, value);
    }

    /// <summary>
    /// Gets the calls of the model that were answered so far, as the agent counts them: the calls that a review of the change made are among them.
    /// </summary>
    public int ModelCalls
    {
        get => modelCalls;
        private set => SetProperty(ref modelCalls, value);
    }

    /// <summary>
    /// Gets the calls of tools that ended so far, as the agent counts them: the steps of <c>verify_change</c> count, and its own call does not.
    /// </summary>
    public int ToolCalls
    {
        get => toolCalls;
        private set => SetProperty(ref toolCalls, value);
    }

    /// <summary>
    /// Gets how many of the calls of tools were denied: by the permissions, by the user, or by a policy that holds whatever the permissions
    /// say, such as the one that keeps the agent inside its workspace.
    /// </summary>
    public int Denials
    {
        get => denials;
        private set => SetProperty(ref denials, value);
    }

    /// <summary>
    /// Gets the calls of the model that were tried again after a failure so far.
    /// </summary>
    public int Retries
    {
        get => retries;
        private set => SetProperty(ref retries, value);
    }

    /// <summary>
    /// Gets the settings of the session: what its runs may do without asking, and what they may use; <see langword="null"/> while no session
    /// is followed.
    /// </summary>
    public SessionSettingsViewModel? Settings
    {
        get => settings;
        private set => SetProperty(ref settings, value);
    }

    /// <summary>
    /// Gets the most messages that the chat shows; the oldest ones of a longer session are left out.
    /// </summary>
    internal int MaxTurns { get; init; } = 100;

    /// <summary>
    /// Follows a session: what happened in it so far is shown, and then everything as it happens. A session that is replaced by another one, or
    /// left again, before the chat left the one that it followed until now, is not followed at all.
    /// </summary>
    /// <param name="session">The session.</param>
    /// <returns>A task that completes when the settings of the session are read; its events come meanwhile and afterwards.</returns>
    public async Task AttachAsync(SessionInfo session)
    {
        ArgumentNullException.ThrowIfNull(session);

        var left = DetachAsync();
        var change = lastChange;

        await left;

        if (change != lastChange)
        {
            return;
        }

        reset();
        this.session = session.Id;
        Workspace = session.Workspace;
        Settings = new(client, session.Id, Requests, ReportUnreachable);
        following = new();
        followed = followAsync(session.Id, following.Token);
        refresh();
        await Settings.LoadAsync();
    }

    /// <summary>
    /// Stops following the session. Its runs go on in the service.
    /// </summary>
    /// <returns>A task that completes when no event of the session comes any more.</returns>
    public Task DetachAsync()
    {
        lastChange++;

        if (following is { } source)
        {
            following = null;
            leaving = leaveAsync(source);
        }

        // Whoever asks while the chat still leaves the session waits for the same end.
        return leaving;
    }

    /// <summary>
    /// Stops following the session when the application leaves the service.
    /// </summary>
    /// <returns>A task that completes when no event of the session comes any more.</returns>
    public async ValueTask DisposeAsync() => await DetachAsync();

    /// <summary>
    /// Shows an event of the session.
    /// </summary>
    /// <param name="happened">The event. An event of a type that a later version of the protocol added is left out.</param>
    internal void Apply(ServiceEvent happened)
    {
        switch (happened.Type)
        {
            case ServiceEventTypes.RunStarted:
                begin(happened);
                break;
            case ServiceEventTypes.Agent:
                report(happened);
                break;
            case ServiceEventTypes.ApprovalRequested:
                Turns[^1].Ask(happened.Approval!);
                Approvals.Add(new(happened.Approval!, answerAsync));
                show("Waiting for your approval.");
                break;
            case ServiceEventTypes.ApprovalAnswered:
                decide(happened, $"{(happened.Approved == true ? "Approved" : "Denied")} by {(happened.Client == client.Name ? "you" : happened.Client)}");
                break;
            case ServiceEventTypes.ApprovalExpired:
                decide(happened, "Not answered in time");
                break;
            case ServiceEventTypes.RunEnded:
                end(happened);
                break;
        }

        refresh();
    }

    private async Task followAsync(string followedSession, CancellationToken cancellationToken)
    {
        try
        {
            await foreach (var happened in client.FollowAsync(followedSession, 0, cancellationToken))
            {
                Apply(happened);
            }
        }
        catch (OperationCanceledException)
        {
            // The application left the session.
            return;
        }
        catch (AgentServiceException exception)
        {
            leave("The connection to the agent service is lost.");
            Problem = exception.Message;
            ReportUnreachable(exception.Message);

            return;
        }

        // The events of a session end when the session is closed, which another client can do.
        leave("The session was closed in the agent service.");
    }

    private void begin(ServiceEvent happened)
    {
        var divider = string.Empty;

        if (happened.Task!.Conversation is { } number)
        {
            if (conversation is not null && conversation != number)
            {
                divider = "A new conversation begins here. The agent knows nothing of the messages above.";
                total = new();
            }

            conversation = number;
            total.Start();
        }

        // What the user reads next is the new message, so the steps of the one before it make room. Its answer stays.
        if (Turns.LastOrDefault() is { } previous)
        {
            previous.AreStepsShown = false;
        }

        Turns.Add(new(happened, client.Name, divider));

        while (Turns.Count > MaxTurns)
        {
            Turns.RemoveAt(0);
            droppedTurns++;
        }

        activeRun = happened.Run;
        starting = false;
        show("The agent started.");
        Iteration = 0;
        count(new(0, 0, 0, 0));
    }

    private void report(ServiceEvent happened)
    {
        Iteration = happened.Iteration!.Value;

        // The agent counts, and the chat shows its counts, so that they are the ones that the run reports at its end. The events do not tell
        // which calls count: a call of verify_change has the events of a call beside those of its steps, and the calls of a review have none.
        if (happened.Counts is { } counts)
        {
            count(counts);
        }

        if (Turns[^1].Report(happened) is { } call)
        {
            show(call.Subject.Length > 0 ? $"{call.Title}: {call.Subject}" : call.Title);
        }
        else if (happened.Kind == "modelRequested")
        {
            show("Waiting for the model.");
        }
    }

    private void decide(ServiceEvent happened, string decision)
    {
        // The request that the user answered here is gone from the list already.
        if (Approvals.FirstOrDefault(approval => approval.Id == happened.ApprovalId) is { } waiting)
        {
            Approvals.Remove(waiting);
        }

        Turns[^1].Decide(happened, decision);

        if (Approvals.Count == 0)
        {
            show("The agent goes on.");
        }
    }

    private void end(ServiceEvent happened)
    {
        var turn = Turns[^1];

        turn.End(RunOutcome.Of(happened.Result!));

        if (turn.IsMessage)
        {
            total.Add(happened.Result!.Usage);
        }

        activeRun = null;
        starting = false;
        stopping = false;
        Approvals.Clear();
        Activity = string.Empty;
    }

    private Task sendAsync()
    {
        var written = messageText;
        var message = TaskRequest.Message(written.Trim(), startsConversation);
        var receiver = session!;
        var chosen = Settings;

        // The run counts as working from here on, so that no second message is sent before the service reports the start of this one.
        starting = true;
        Problem = null;
        refresh();

        // The user can have changed the settings a moment before, so the message waits until the service has them.
        return Requests.StartRunAsync(async refusal =>
        {
            // The chat can have left the session meanwhile, and what the user wrote is then still there to be sent in another one.
            if (!ReferenceEquals(Settings, chosen))
            {
                return;
            }

            if (!await startAsync(receiver, message, refusal))
            {
                starting = false;
                refresh();

                return;
            }

            // What the user writes and chooses while the message is on its way is for the next one.
            if (message.NewConversation)
            {
                StartsConversation = false;
            }

            if (messageText == written)
            {
                MessageText = string.Empty;
            }
        });
    }

    /// <returns>Whether the service started the run of the message.</returns>
    private async Task<bool> startAsync(string receiver, TaskRequest message, string? refusal)
    {
        if (refusal is null)
        {
            return await SendAsync(() => client.StartRunAsync(receiver, message, CancellationToken.None));
        }

        Problem = $"The message was not sent, because the service did not confirm the settings that were changed before it. {refusal}";

        return false;
    }

    private async Task stopAsync()
    {
        show("Stopping. The run ends at the next step of the agent.");
        stopping = true;
        refresh();

        if (!await SendAsync(() => client.StopRunAsync(session!, activeRun!, CancellationToken.None)))
        {
            stopping = false;

            // The run can have ended meanwhile, and the connection to it can be lost.
            if (activeRun is not null)
            {
                show("The run could not be stopped.");
            }

            refresh();
        }
    }

    private Task<bool> answerAsync(ApprovalViewModel approval, bool approved) =>
        SendAsync(async () =>
        {
            try
            {
                await client.AnswerAsync(session!, approval.Run, approval.Id, approved, CancellationToken.None);
            }
            catch (AgentServiceException exception) when (exception.Status == HttpStatusCode.Conflict)
            {
                // Another client answered first, or nobody answered in time. The events of the session say which.
            }

            Approvals.Remove(approval);
        });

    // What the agent still does until its run ends says less than that the run stops.
    private void show(string words)
    {
        if (!stopping)
        {
            Activity = words;
        }
    }

    private void count(CountsInfo counts)
    {
        ModelCalls = counts.ModelCalls;
        Retries = counts.ModelRetries;
        ToolCalls = counts.ToolCalls;
        Denials = counts.DeniedCalls;
    }

    private void reset()
    {
        Turns.Clear();
        Approvals.Clear();
        droppedTurns = 0;
        conversation = null;
        total = new();
        StartsConversation = false;
        Iteration = 0;
        count(new(0, 0, 0, 0));
    }

    private async Task leaveAsync(CancellationTokenSource source)
    {
        await source.CancelAsync();
        await followed;
        source.Dispose();
        leave(string.Empty);
    }

    // What the agent did stays on the screen, so that the user can still read it.
    private void leave(string reason)
    {
        Turns.LastOrDefault()?.Stop();
        session = null;
        activeRun = null;
        starting = false;
        stopping = false;
        Workspace = null;
        Settings = null;
        Approvals.Clear();
        Activity = reason;
        refresh();
    }

    private void refresh()
    {
        OnPropertyChanged(nameof(IsRunning));
        OnPropertyChanged(nameof(Hint));
        OnPropertyChanged(nameof(HasConversation));
        OnPropertyChanged(nameof(Total));
        OnPropertyChanged(nameof(DroppedTurns));
        SendCommand.NotifyCanExecuteChanged();
        StopCommand.NotifyCanExecuteChanged();
    }
}
