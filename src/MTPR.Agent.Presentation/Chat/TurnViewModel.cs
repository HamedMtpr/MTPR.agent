using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using MTPR.Agent.Client;
using MTPR.Agent.Presentation.Formatting;

namespace MTPR.Agent.Presentation.Chat;

/// <summary>
/// A message of the user and everything that the agent did for its answer: the calls of its tools one after the other, what the model wrote
/// between them, what the user should know about the way, and then the answer itself. The user closes the steps and keeps the answer; the
/// steps close by themselves when the next message starts. A task of another client that is no message is shown in the same way.
/// </summary>
public sealed class TurnViewModel : ObservableObject
{
    private const int longestText = 20_000;

    // The turn says the start and the end of its run itself, and the calls of the model are counted beside the chat.
    private static readonly HashSet<string> quiet = ["runStarted", "runCompleted", "usageReported", "modelRequested", "modelResponded"];

    private static readonly HashSet<string> problems =
    [
        "permissionDenied", "modelRetried", "warning", "limitReached", "nativeToolsRefused",
        "checkpointFailed", "extensionFailed", "extensionWarning", "knowledgeFailed", "knowledgeWarning",
    ];

    private readonly ObservableCollection<ChatStep> steps = [];

    // The calls that have not ended, by their identifiers, and the requests for approval that wait, with the calls that they are about.
    private readonly OrderedDictionary<string, ToolCallViewModel> working = [];
    private readonly Dictionary<string, (string Action, ToolCallViewModel? Call)> requests = [];

    private ToolCallViewModel? plan;
    private int droppedSteps;
    private bool areStepsShown = true;
    private IReadOnlyList<FormattedBlock> answer = [];
    private RunOutcome? outcome;

    /// <summary>
    /// Initializes the turn of a run that started.
    /// </summary>
    /// <param name="started">The start of the run, as the service reported it.</param>
    /// <param name="ownName">The name under which this application is known to the service.</param>
    /// <param name="divider">What separates the turn from the one before it; empty when they belong together.</param>
    internal TurnViewModel(ServiceEvent started, string ownName, string divider)
    {
        var task = started.Task!;
        var text = Wording.Cut(task.Kind == "continuation" ? $"Continuation of the task '{task.Identifier}'." : task.Text, longestText);

        Run = started.Run;
        Author = started.Client == ownName ? "You" : started.Client!;
        Time = Wording.TimeOf(started.Time);
        Divider = divider;
        Remark = remarkOf(task);
        IsRightToLeft = ReadingDirection.IsRightToLeft(text);
        Text = IsRightToLeft ? ReadingDirection.KeepSigns(text) : text;
    }

    /// <summary>
    /// Gets the run that answers the message.
    /// </summary>
    public string Run { get; }

    /// <summary>
    /// Gets who wrote the message: the user of this application, or another client of the service.
    /// </summary>
    public string Author { get; }

    /// <summary>
    /// Gets when the message was sent, as a time of the day of the user.
    /// </summary>
    public string Time { get; }

    /// <summary>
    /// Gets what separates the turn from the one before it, such as that a new conversation begins; empty when they belong together.
    /// </summary>
    public string Divider { get; }

    /// <summary>
    /// Gets what the user should know about a task that is no message; empty for a message.
    /// </summary>
    public string Remark { get; }

    /// <summary>
    /// Gets the message, prepared for the screen when it is written from right to left.
    /// </summary>
    public string Text { get; }

    /// <summary>
    /// Gets a value indicating whether the message is written from right to left.
    /// </summary>
    public bool IsRightToLeft { get; }

    /// <summary>
    /// Gets the steps of the agent, the first one first; empty while they are not shown, so that a long chat stays light.
    /// </summary>
    public IReadOnlyList<ChatStep> Steps => areStepsShown ? steps : [];

    /// <summary>
    /// Gets a value indicating whether the agent did anything on the way to its answer.
    /// </summary>
    public bool HasSteps => steps.Count > 0;

    /// <summary>
    /// Gets the number of the steps, such as <c>12 steps</c>.
    /// </summary>
    public string StepsTitle => Wording.Count(steps.Count + droppedSteps, "step");

    /// <summary>
    /// Gets how many steps are left out, because the run had too many to show them all; empty when none are.
    /// </summary>
    public string DroppedSteps => droppedSteps == 0 ? string.Empty : $"{Wording.Count(droppedSteps, "earlier step")} left out.";

    /// <summary>
    /// Gets or sets a value indicating whether the steps are shown.
    /// </summary>
    public bool AreStepsShown
    {
        get => areStepsShown;
        set
        {
            SetProperty(ref areStepsShown, value);
            OnPropertyChanged(nameof(Steps));
        }
    }

    /// <summary>
    /// Gets how the run ended; <see langword="null"/> while it works.
    /// </summary>
    public RunOutcome? Outcome
    {
        get => outcome;
        private set => SetProperty(ref outcome, value);
    }

    /// <summary>
    /// Gets the blocks of the answer, or of the reason why the run ended without one; empty while the run works.
    /// </summary>
    public IReadOnlyList<FormattedBlock> Answer
    {
        get => answer;
        private set => SetProperty(ref answer, value);
    }

    /// <summary>
    /// Gets a value indicating whether the turn is a message of the conversation, and no other task.
    /// </summary>
    internal bool IsMessage => Remark.Length == 0;

    /// <summary>
    /// Gets the most steps that the turn keeps; the oldest steps of a longer run are left out.
    /// </summary>
    internal int MaxSteps { get; init; } = 500;

    /// <summary>
    /// Shows something that the agent reported.
    /// </summary>
    /// <param name="happened">What the agent reported. Something of a kind that a later version added is shown in the words of the agent.</param>
    /// <returns>The call that started with it; <see langword="null"/> when none did.</returns>
    internal ToolCallViewModel? Report(ServiceEvent happened)
    {
        switch (happened.Kind, happened.Call)
        {
            case ("toolStarted", { } call):
                return start(call, happened.Time);
            case ("toolCompleted", { } call):
                (working.GetValueOrDefault(call.Id) ?? start(call, happened.Time)).End(call, happened.Time);
                working.Remove(call.Id);
                break;
            case ("permissionDenied", { } call) when working.ContainsKey(call.Id):
                // The call ends as denied after this, and says then why.
                break;
            case ("modelCommented", _):
                add(new CommentStep(happened.Time, happened.Message!));
                break;
            case ({ } kind, _) when !quiet.Contains(kind):
                add(new NoticeStep(happened.Time, Wording.Words(kind), happened.Message!, problems.Contains(kind)));
                break;
        }

        return null;
    }

    /// <summary>
    /// Remembers what a request for approval is about, so that its decision is shown there.
    /// </summary>
    /// <param name="approval">The request.</param>
    internal void Ask(ApprovalInfo approval) =>
        requests[approval.Id] = (approval.Action, working.Values.LastOrDefault(call => call.Tool == approval.Action));

    /// <summary>
    /// Shows how a request for approval was decided: at the call that it is about, or as a step of its own when it is about no call.
    /// </summary>
    /// <param name="happened">The answer to the request, or its end without one.</param>
    /// <param name="decision">The decision, such as <c>Approved by you</c>.</param>
    internal void Decide(ServiceEvent happened, string decision)
    {
        if (!requests.Remove(happened.ApprovalId!, out var request))
        {
            return;
        }

        if (request.Call is { } call)
        {
            call.Approval = decision;
        }
        else
        {
            add(new NoticeStep(happened.Time, decision, Wording.NameOf(request.Action), happened.Type == ServiceEventTypes.ApprovalExpired));
        }
    }

    /// <summary>
    /// Shows how the run ended.
    /// </summary>
    /// <param name="ended">The end of the run.</param>
    internal void End(RunOutcome ended)
    {
        Stop();
        Answer = FormattedText.Parse(ended.Summary);
        Outcome = ended;
    }

    /// <summary>
    /// Shows that nothing works any more: the run ended, or the application does not follow it any more.
    /// </summary>
    internal void Stop()
    {
        foreach (var call in working.Values)
        {
            call.Stop();
        }

        working.Clear();
        requests.Clear();
    }

    private static string remarkOf(TaskInfo task) =>
        task.Kind switch
        {
            "message" => string.Empty,
            "engineering" => $"Engineering task '{task.Identifier}' ({Wording.Words(task.EngineeringKind)}), which is no part of the conversation.",
            "continuation" => "Engineering task, which is no part of the conversation.",
            _ => "Coding task, which is no part of the conversation.",
        };

    private ToolCallViewModel start(ToolCallInfo call, DateTimeOffset startedAt)
    {
        ToolCallViewModel started = new(call, startedAt);

        // Only the plan that holds now is open; the ones before it are history.
        if (started.IsPlan)
        {
            plan?.IsExpanded = false;
            plan = started;
        }

        working[call.Id] = started;

        if (call.Parent is { } parent && working.TryGetValue(parent, out var composite))
        {
            composite.Steps.Add(started);
        }
        else
        {
            add(started);
        }

        return started;
    }

    private void add(ChatStep step)
    {
        steps.Add(step);

        while (steps.Count > MaxSteps)
        {
            steps.RemoveAt(0);
            droppedSteps++;
        }

        OnPropertyChanged(nameof(HasSteps));
        OnPropertyChanged(nameof(StepsTitle));
        OnPropertyChanged(nameof(DroppedSteps));
    }
}
