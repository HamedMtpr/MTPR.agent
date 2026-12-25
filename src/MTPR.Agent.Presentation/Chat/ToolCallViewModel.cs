using System.Collections.ObjectModel;
using MTPR.Agent.Client;

namespace MTPR.Agent.Presentation.Chat;

/// <summary>
/// A tool call: what the agent does, how far it is, and what came of it. The user opens it to see its details. A call that says something
/// which the user should see - a change of a file, an error, a failed test - opens itself when it ends.
/// </summary>
public sealed class ToolCallViewModel : ChatStep
{
    private static readonly TimeSpan shortestShown = TimeSpan.FromSeconds(1);

    private readonly DateTimeOffset startedAt;
    private ToolCallInfo call;
    private ToolCallState state = ToolCallState.Running;
    private ToolCallDetails? details;
    private string note = string.Empty;
    private string approval = string.Empty;
    private string duration = string.Empty;
    private bool isExpanded;

    /// <summary>
    /// Initializes a call that starts.
    /// </summary>
    /// <param name="call">The call, as the service reported it.</param>
    /// <param name="startedAt">When it started.</param>
    internal ToolCallViewModel(ToolCallInfo call, DateTimeOffset startedAt)
        : base(startedAt)
    {
        this.call = call;
        this.startedAt = startedAt;
        Title = Wording.NameOf(call.Tool);
        Subject = ToolCallSubject.Of(call.Arguments);

        // A plan is written to be read.
        isExpanded = IsPlan;
    }

    /// <summary>
    /// Gets what the agent does, such as <c>Edit file</c>.
    /// </summary>
    public string Title { get; }

    /// <summary>
    /// Gets what the call is about, such as the path of a file or a command; empty when its arguments do not say it.
    /// </summary>
    public string Subject { get; }

    /// <summary>
    /// Gets a value indicating whether the call is about a file or a directory. The end of a path says more than its beginning, which is the
    /// other way round for a command.
    /// </summary>
    public bool IsAboutPath => Subject.AsSpan().ContainsAny('/', '\\') && !Subject.Contains(' ');

    /// <summary>
    /// Gets the calls that this one makes as its steps, as <c>verify_change</c> does.
    /// </summary>
    public ObservableCollection<ToolCallViewModel> Steps { get; } = [];

    /// <summary>
    /// Gets how far the call is, and how it ended.
    /// </summary>
    public ToolCallState State
    {
        get => state;
        private set
        {
            SetProperty(ref state, value);
            OnPropertyChanged(nameof(IsRunning));
            OnPropertyChanged(nameof(HasSucceeded));
            OnPropertyChanged(nameof(HasFailed));
        }
    }

    /// <summary>
    /// Gets a value indicating whether the tool works.
    /// </summary>
    public bool IsRunning => state == ToolCallState.Running;

    /// <summary>
    /// Gets a value indicating whether the tool did what it was called for.
    /// </summary>
    public bool HasSucceeded => state == ToolCallState.Succeeded;

    /// <summary>
    /// Gets a value indicating whether the call failed or was not allowed.
    /// </summary>
    public bool HasFailed => state is ToolCallState.Failed or ToolCallState.Denied;

    /// <summary>
    /// Gets what came of the call in a few words; empty while it runs, and when there is nothing to say.
    /// </summary>
    public string Note
    {
        get => note;
        private set => SetProperty(ref note, value);
    }

    /// <summary>
    /// Gets how the request for approval of the call was decided, such as <c>Approved by you</c>; empty when the call asked for none, and
    /// while the request waits for an answer.
    /// </summary>
    public string Approval
    {
        get => approval;
        internal set => SetProperty(ref approval, value);
    }

    /// <summary>
    /// Gets how long the call took; empty while it runs, and when it took no time that is worth a word.
    /// </summary>
    public string Duration
    {
        get => duration;
        private set => SetProperty(ref duration, value);
    }

    /// <summary>
    /// Gets or sets a value indicating whether the details are shown.
    /// </summary>
    public bool IsExpanded
    {
        get => isExpanded;
        set
        {
            SetProperty(ref isExpanded, value);
            OnPropertyChanged(nameof(Details));
        }
    }

    /// <summary>
    /// Gets the details; <see langword="null"/> while they are not shown, because a run has many calls and the user opens few of them.
    /// </summary>
    public ToolCallDetails? Details => isExpanded ? details ??= new(call) : null;

    /// <summary>
    /// Gets the name of the tool, as the protocol writes it.
    /// </summary>
    internal string Tool => call.Tool;

    /// <summary>
    /// Gets a value indicating whether the call writes the plan of the agent down.
    /// </summary>
    internal bool IsPlan => call.Tool == PlanStep.Tool;

    /// <summary>
    /// Shows how the call ended.
    /// </summary>
    /// <param name="ended">The call with its result, as the service reported it.</param>
    /// <param name="endedAt">When it ended.</param>
    internal void End(ToolCallInfo ended, DateTimeOffset endedAt)
    {
        call = ended;
        details = null;
        State = ended.Status switch
        {
            "succeeded" => ToolCallState.Succeeded,
            "denied" => ToolCallState.Denied,
            _ => ToolCallState.Failed,
        };
        Note = ToolCallNote.Of(ended, state);
        Duration = endedAt - startedAt >= shortestShown ? Wording.DurationOf(endedAt - startedAt) : string.Empty;

        // Setting the property shows the new details also when the user opened the call while it ran.
        IsExpanded = isExpanded
            || ended.Changes.Count > 0
            || ended.Tests is { Failed: > 0 }
            || ended.Diagnostics.Any(diagnostic => diagnostic.Severity == "error");
    }

    /// <summary>
    /// Shows that the run ended, or that the connection to it was lost, while the call was running.
    /// </summary>
    internal void Stop() => State = ToolCallState.Stopped;
}
