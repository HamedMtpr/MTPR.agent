namespace MTPR.Agent.Core.Builders;

/// <summary>
/// Hands out a limited number of characters to the texts of one source of context.
/// </summary>
/// <param name="limit">The upper bound on the characters that the source may add.</param>
internal sealed class ContextBudget(int limit)
{
    public int Used { get; private set; }

    public bool Exceeded { get; private set; }

    /// <returns>The text within the limit, or <see langword="null"/> when nothing is left.</returns>
    public string? Take(string content)
    {
        var available = limit - Used;

        if (content.Length <= available)
        {
            Used += content.Length;

            return content;
        }

        Exceeded = true;
        Used = limit;

        return available == 0 ? null : $"{ContextText.Cut(content, available)}{Environment.NewLine}{ContextText.ShortenedNotice}";
    }
}
