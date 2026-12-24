using System.Collections.ObjectModel;
using System.Globalization;
using System.Net;
using CommunityToolkit.Mvvm.Input;
using MTPR.Agent.Client;

namespace MTPR.Agent.Presentation;

/// <summary>
/// The run of a task in the session of a workspace. The user enters a task, starts it and stops it. While the run works, the view shows
/// what it does as the service reports it: its calls of the model and of tools, what the permissions denied, what was tried again, and
/// the requests for approval, which the user answers here. When the run ended, the view shows how it ended, what it used and what it cost.
/// The view counts nothing by itself: it shows the counts of the agent, which are the ones that the run reports at its end.
/// The view follows the session and not only its own runs, so a run that another client started in the session is shown as well.
/// </summary>
public sealed class RunViewModel : ServiceViewModel, IAsyncDisposable
{
    private const int longestText = 500;

    // The service reports the start and the end of a run itself, with more than these steps of the agent say.
    private static readonly HashSet<string> quiet = ["runStarted", "runCompleted", "usageReported"];

    private static readonly HashSet<string> problems =
    [
        "permissionDenied", "modelRetried", "warning", "limitReached", "nativeToolsRefused",
        "checkpointFailed", "extensionFailed", "extensionWarning", "knowledgeFailed", "knowledgeWarning",
    ];

    private readonly AgentServiceClient client;
    private CancellationTokenSource? following;
    private Task followed = Task.CompletedTask;
    private string? session;
    private string? activeRun;
    private bool starting;
    private bool stopping;
    private string? workspace;
    private string taskText = string.Empty;
    private string activity = string.Empty;
    private int iteration;
    private int modelCalls;
    private int toolCalls;
    private int denials;
    private int retries;
    private RunOutcome? outcome;

    /// <summary>
    /// Initializes the view of a run.
    /// </summary>
    /// <param name="client">The client of the service.</param>
    /// <param name="unreachable">Receives the message of a request that did not reach the service.</param>
    public RunViewModel(AgentServiceClient client, Action<string> unreachable)
        : base(unreachable)
    {
        ArgumentNullException.ThrowIfNull(client);

        this.client = client;
        StartCommand = new AsyncRelayCommand(startAsync, () => session is not null && !IsRunning && !string.IsNullOrWhiteSpace(taskText));
        StopCommand = new AsyncRelayCommand(stopAsync, () => activeRun is not null && !stopping);
    }

    /// <summary>
    /// Gets what the last run of the session did, the first thing first.
    /// </summary>
    public ObservableCollection<EventLine> Events { get; } = [];

    /// <summary>
    /// Gets the requests for approval that wait for an answer.
    /// </summary>
    public ObservableCollection<ApprovalViewModel> Approvals { get; } = [];

    /// <summary>
    /// Gets the command that starts a run with the task.
    /// </summary>
    public IAsyncRelayCommand StartCommand { get; }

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
    /// Gets or sets the task, as the user writes it.
    /// </summary>
    public string TaskText
    {
        get => taskText;
        set
        {
            SetProperty(ref taskText, value);
            StartCommand.NotifyCanExecuteChanged();
        }
    }

    /// <summary>
    /// Gets a value indicating whether a run works in the session, or is about to.
    /// </summary>
    public bool IsRunning => starting || activeRun is not null;

    /// <summary>
    /// Gets a value indicating whether the start of a run is on its way to the service, which did not report the run yet.
    /// </summary>
    internal bool IsStarting => starting;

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
    /// Gets how the last run ended; <see langword="null"/> while it works, and before the first run.
    /// </summary>
    public RunOutcome? Outcome
    {
        get => outcome;
        private set => SetProperty(ref outcome, value);
    }

    /// <summary>
    /// Gets the most lines that the live display keeps; the oldest lines of a longer run are dropped.
    /// </summary>
    internal int MaxLines { get; init; } = 2000;

    /// <summary>
    /// Follows a session: what happened in it so far is shown, and then everything as it happens.
    /// </summary>
    /// <param name="session">The session.</param>
    /// <returns>A task that completes when the session before it is left; the events of the session come afterwards.</returns>
    public async Task AttachAsync(SessionInfo session)
    {
        ArgumentNullException.ThrowIfNull(session);

        await DetachAsync();
        reset();
        this.session = session.Id;
        Workspace = session.Workspace;
        following = new();
        followed = followAsync(session.Id, following.Token);
        refresh();
    }

    /// <summary>
    /// Stops following the session. Its runs go on in the service.
    /// </summary>
    /// <returns>A task that completes when no event of the session comes any more.</returns>
    public async Task DetachAsync()
    {
        if (following is not { } source)
        {
            return;
        }

        following = null;
        await source.CancelAsync();
        await followed;
        source.Dispose();
        leave(string.Empty);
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
                reset();
                activeRun = happened.Run;
                starting = false;
                Activity = "The agent started.";
                add(happened, string.Empty, "Run started", $"{happened.Run} by {happened.Client}: {describe(happened.Task!)}", isProblem: false);
                break;
            case ServiceEventTypes.Agent:
                report(happened);
                break;
            case ServiceEventTypes.ApprovalRequested:
                Approvals.Add(new(happened.Approval!, answerAsync));
                Activity = "Waiting for your approval.";
                add(happened, string.Empty, "Approval requested", $"{happened.Approval!.Action}: {happened.Approval.Details}", isProblem: false);
                break;
            case ServiceEventTypes.ApprovalAnswered:
                var approved = happened.Approved == true;

                decide(happened, $"{(approved ? "Approved" : "Denied")} by {happened.Client}.", !approved);
                break;
            case ServiceEventTypes.ApprovalExpired:
                decide(happened, "Nobody answered in time, so the request counts as denied.", isProblem: true);
                break;
            case ServiceEventTypes.RunEnded:
                var ended = RunOutcome.Of(happened.Result!);

                activeRun = null;
                starting = false;
                stopping = false;
                Approvals.Clear();
                Outcome = ended;
                Activity = string.Empty;
                add(happened, string.Empty, "Run ended", ended.Title, !ended.Succeeded);
                break;
        }

        refresh();
    }

    private static string describe(TaskInfo task) => task.Text.Length > 0 ? task.Text : $"continuation of the task '{task.Identifier}'";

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

    private void report(ServiceEvent happened)
    {
        var kind = happened.Kind!;
        var message = happened.Message!;

        Iteration = happened.Iteration!.Value;
        Activity = kind switch
        {
            "modelRequested" => "Waiting for the model.",
            "toolStarted" => $"Running the tool {message}.",
            _ => Activity,
        };

        // The agent counts, and the view shows its counts, so that they are the ones that the run reports at its end. The events do not tell
        // which calls count: a call of verify_change has the events of a call beside those of its steps, and the calls of a review have none.
        if (happened.Counts is { } counts)
        {
            ModelCalls = counts.ModelCalls;
            Retries = counts.ModelRetries;
            ToolCalls = counts.ToolCalls;
            Denials = counts.DeniedCalls;
        }

        if (!quiet.Contains(kind))
        {
            add(happened, Iteration.ToString(CultureInfo.InvariantCulture), Wording.Words(kind), message, problems.Contains(kind));
        }
    }

    private void decide(ServiceEvent happened, string decision, bool isProblem)
    {
        // The request that the user answered here is gone from the list already.
        if (Approvals.FirstOrDefault(approval => approval.Id == happened.ApprovalId) is { } waiting)
        {
            Approvals.Remove(waiting);
        }

        add(happened, string.Empty, "Approval decided", $"{happened.ApprovalId}: {decision}", isProblem);
    }

    private void add(ServiceEvent happened, string step, string kind, string text, bool isProblem)
    {
        var line = text.ReplaceLineEndings(" ");

        Events.Add(new(Wording.TimeOf(happened.Time), step, kind, line.Length <= longestText ? line : line[..longestText] + "...", isProblem));

        while (Events.Count > MaxLines)
        {
            Events.RemoveAt(0);
        }
    }

    private async Task startAsync()
    {
        // The run counts as working from here on, so that no second one is started before the service reports the start of this one.
        starting = true;
        refresh();

        if (!await SendAsync(() => client.StartRunAsync(session!, TaskRequest.Coding(taskText.Trim()), CancellationToken.None)))
        {
            starting = false;
            refresh();
        }
    }

    private async Task stopAsync()
    {
        stopping = true;
        Activity = "Stopping. The run ends at the next step of the agent.";
        refresh();

        if (!await SendAsync(() => client.StopRunAsync(session!, activeRun!, CancellationToken.None)))
        {
            stopping = false;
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

    private void reset()
    {
        Events.Clear();
        Approvals.Clear();
        Outcome = null;
        Iteration = 0;
        ModelCalls = 0;
        ToolCalls = 0;
        Denials = 0;
        Retries = 0;
    }

    // What the last run did stays on the screen, so that the user can still read it.
    private void leave(string reason)
    {
        session = null;
        activeRun = null;
        starting = false;
        stopping = false;
        Workspace = null;
        Approvals.Clear();
        Activity = reason;
        refresh();
    }

    private void refresh()
    {
        OnPropertyChanged(nameof(IsRunning));
        StartCommand.NotifyCanExecuteChanged();
        StopCommand.NotifyCanExecuteChanged();
    }
}
