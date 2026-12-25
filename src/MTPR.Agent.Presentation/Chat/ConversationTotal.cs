using MTPR.Agent.Client;

namespace MTPR.Agent.Presentation.Chat;

/// <summary>
/// Adds up what the messages of a conversation cost, so that the user sees it while the conversation goes on. The agent says what every
/// run cost. What a run cost whose model has no price in the settings is not known, and the total says that it is not.
/// </summary>
internal sealed class ConversationTotal
{
    private readonly SortedDictionary<string, decimal> costs = new(StringComparer.Ordinal);
    private int messages;
    private bool isPartlyUnknown;

    /// <summary>
    /// Counts a message that was sent.
    /// </summary>
    public void Start() => messages++;

    /// <summary>
    /// Adds what the answer to a message cost.
    /// </summary>
    /// <param name="usage">What the run used; <see langword="null"/> when it reported nothing.</param>
    public void Add(UsageInfo? usage)
    {
        if (usage is { Cost: { } cost })
        {
            costs[usage.Currency] = costs.GetValueOrDefault(usage.Currency) + cost;
        }
        else
        {
            isPartlyUnknown = true;
        }
    }

    /// <summary>
    /// Writes the total, such as <c>3 messages, 0.0123 USD</c>.
    /// </summary>
    /// <returns>The words; empty before the first message.</returns>
    public override string ToString()
    {
        if (messages == 0)
        {
            return string.Empty;
        }

        List<string> parts = [.. costs.Select(cost => Wording.CostOf(cost.Value, cost.Key))];

        if (isPartlyUnknown)
        {
            parts.Add("unknown cost");
        }

        return parts.Count == 0 ? Wording.Count(messages, "message") : $"{Wording.Count(messages, "message")}, {string.Join(" + ", parts)}";
    }
}
