using MTPR.Agent.Presentation.Formatting;

namespace MTPR.Agent.Presentation.Chat;

/// <summary>
/// What the model wrote beside its tool calls, such as what it is about to do and why.
/// </summary>
public sealed class CommentStep : ChatStep
{
    /// <summary>
    /// Initializes the comment.
    /// </summary>
    /// <param name="moment">When the model wrote it.</param>
    /// <param name="text">What it wrote.</param>
    internal CommentStep(DateTimeOffset moment, string text)
        : base(moment)
    {
        Blocks = FormattedText.Parse(text);
    }

    /// <summary>
    /// Gets the blocks of the text.
    /// </summary>
    public IReadOnlyList<FormattedBlock> Blocks { get; }
}
