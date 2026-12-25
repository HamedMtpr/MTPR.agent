using CommunityToolkit.Mvvm.ComponentModel;

namespace MTPR.Agent.Presentation.Chat;

/// <summary>
/// A limit of what the answer to one message may use, as the user edits it. An empty text leaves the limit to the settings of the service.
/// </summary>
public sealed class LimitViewModel : ObservableObject
{
    private readonly decimal factor;
    private readonly bool isWhole;
    private string unit;
    private string text = string.Empty;
    private string hint = string.Empty;

    // The text that stands for the limit of the session, from which the user departs.
    private string settled = string.Empty;

    /// <summary>
    /// Initializes the limit.
    /// </summary>
    /// <param name="name">The name of the limit in the settings.</param>
    /// <param name="title">What it limits, in a word or two.</param>
    /// <param name="unit">The unit in which the user writes it; empty when the title says it.</param>
    /// <param name="factor">How much one unit of the user is in the settings.</param>
    /// <param name="isWhole">Whether only a whole number makes sense.</param>
    internal LimitViewModel(string name, string title, string unit, decimal factor = 1, bool isWhole = true)
    {
        Name = name;
        Title = title;
        this.unit = unit;
        this.factor = factor;
        this.isWhole = isWhole;
    }

    /// <summary>
    /// Gets what the limit is about, in a word or two.
    /// </summary>
    public string Title { get; }

    /// <summary>
    /// Gets the unit in which the user writes the limit; empty when the title says it.
    /// </summary>
    public string Unit
    {
        get => unit;
        internal set => SetProperty(ref unit, value);
    }

    /// <summary>
    /// Gets or sets the limit, as the user writes it.
    /// </summary>
    public string Text
    {
        get => text;
        set => SetProperty(ref text, value);
    }

    /// <summary>
    /// Gets what holds while the text is empty: the limit of the settings of the service, or that there is none.
    /// </summary>
    public string Hint
    {
        get => hint;
        private set => SetProperty(ref hint, value);
    }

    /// <summary>
    /// Gets the name of the limit in the settings.
    /// </summary>
    internal string Name { get; }

    /// <summary>
    /// Gets a value indicating whether the user wrote something else than the limit of the session.
    /// </summary>
    internal bool IsEdited => text != settled;

    /// <summary>
    /// Shows the limit of the session. What the user is writing stays.
    /// </summary>
    /// <param name="own">The limit that the session has of its own, as the settings write it.</param>
    /// <param name="inherited">The limit of the settings of the service.</param>
    internal void Show(decimal? own, decimal? inherited)
    {
        var shown = own is { } number ? textOf(number) : string.Empty;

        Hint = inherited is { } other ? textOf(other) : "No limit";

        if (!IsEdited)
        {
            Text = shown;
        }

        settled = shown;
    }

    /// <summary>
    /// Takes a text that was sent as the limit of the session.
    /// </summary>
    /// <param name="sent">The text. The user can have written something else since then.</param>
    internal void Settle(string sent) => settled = sent;

    /// <summary>
    /// Reads what the user wrote.
    /// </summary>
    /// <param name="limit">Receives the limit, as the settings write it; <see langword="null"/> when the text is empty.</param>
    /// <returns>What is wrong with the text; <see langword="null"/> when nothing is.</returns>
    internal string? Read(out decimal? limit)
    {
        limit = null;

        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        if (!NumberText.TryRead(text, out var number))
        {
            return $"{Title}: '{text.Trim()}' is no number. A number has a decimal point and no other separators, such as 1500 or 0.5.";
        }

        if (number <= 0)
        {
            return $"{Title}: a limit must be greater than zero. An empty field leaves it to the settings.";
        }

        if (isWhole && number != decimal.Truncate(number))
        {
            return $"{Title}: '{text.Trim()}' is no whole number.";
        }

        limit = isWhole ? decimal.Truncate(number) : number * factor;

        return null;
    }

    /// <summary>
    /// Writes a limit with its unit, such as <c>30 minutes</c>.
    /// </summary>
    /// <param name="limit">The limit, as the settings write it.</param>
    /// <returns>The words.</returns>
    internal string Describe(decimal limit)
    {
        var number = textOf(limit);
        var things = unit.Length > 0 ? unit : Title.ToLowerInvariant();

        return $"{number} {(number == "1" ? things.TrimEnd('s') : things)}";
    }

    // A number that is converted can have no end, and nobody reads more of it than this.
    private string textOf(decimal limit) => NumberText.Of(factor == 1 ? limit : decimal.Round(limit / factor, 2));
}
