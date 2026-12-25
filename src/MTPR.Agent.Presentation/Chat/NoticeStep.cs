namespace MTPR.Agent.Presentation.Chat;

/// <summary>
/// Something that the user should know about the run and that is no tool call, such as a call of the model that is tried again.
/// </summary>
public sealed class NoticeStep : ChatStep
{
    /// <summary>
    /// Initializes the notice.
    /// </summary>
    /// <param name="moment">When it happened.</param>
    /// <param name="title">What happened, in a few words.</param>
    /// <param name="text">The details, in the words of the agent.</param>
    /// <param name="isProblem">Whether something did not go as the agent wanted.</param>
    internal NoticeStep(DateTimeOffset moment, string title, string text, bool isProblem)
        : base(moment)
    {
        Title = title;
        Text = text;
        IsProblem = isProblem;
    }

    /// <summary>
    /// Gets what happened, in a few words.
    /// </summary>
    public string Title { get; }

    /// <summary>
    /// Gets the details, in the words of the agent.
    /// </summary>
    public string Text { get; }

    /// <summary>
    /// Gets a value indicating whether something did not go as the agent wanted.
    /// </summary>
    public bool IsProblem { get; }
}
