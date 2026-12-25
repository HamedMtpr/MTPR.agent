using CommunityToolkit.Mvvm.ComponentModel;

namespace MTPR.Agent.Presentation.Chat;

/// <summary>
/// Something that the agent did, or that happened to it, on the way to its answer.
/// </summary>
/// <param name="moment">When it happened.</param>
public abstract class ChatStep(DateTimeOffset moment) : ObservableObject
{
    /// <summary>
    /// Gets when it happened, as a time of the day of the user.
    /// </summary>
    public string Time { get; } = Wording.TimeOf(moment);
}
