using CommunityToolkit.Mvvm.Input;
using MTPR.Agent.Client;

namespace MTPR.Agent.Presentation;

/// <summary>
/// A request of a run for the approval of the user, which waits for an answer. The user approves or denies it; another client of the service
/// can answer it first, and without an answer in time it counts as denied.
/// </summary>
public sealed class ApprovalViewModel
{
    /// <summary>
    /// Initializes the request.
    /// </summary>
    /// <param name="approval">The request, as the service reported it.</param>
    /// <param name="answer">Sends the answer of the user: whether the action is approved.</param>
    internal ApprovalViewModel(ApprovalInfo approval, Func<ApprovalViewModel, bool, Task> answer)
    {
        Id = approval.Id;
        Run = approval.Run;
        Action = approval.Action;
        Details = approval.Details;
        Waits = approval.ExpiresAt is { } expires
            ? $"Without an answer it counts as denied at {Wording.TimeOf(expires)}."
            : "It waits for an answer until the run stops.";
        ApproveCommand = new AsyncRelayCommand(() => answer(this, true));
        DenyCommand = new AsyncRelayCommand(() => answer(this, false));
    }

    /// <summary>
    /// Gets the identifier of the request.
    /// </summary>
    public string Id { get; }

    /// <summary>
    /// Gets the run that asks.
    /// </summary>
    public string Run { get; }

    /// <summary>
    /// Gets what the run wants to do, such as the name of a tool.
    /// </summary>
    public string Action { get; }

    /// <summary>
    /// Gets what exactly the run wants to do, in words for the user.
    /// </summary>
    public string Details { get; }

    /// <summary>
    /// Gets how long the request waits for an answer.
    /// </summary>
    public string Waits { get; }

    /// <summary>
    /// Gets the command that approves the action.
    /// </summary>
    public IAsyncRelayCommand ApproveCommand { get; }

    /// <summary>
    /// Gets the command that denies the action.
    /// </summary>
    public IAsyncRelayCommand DenyCommand { get; }
}
