namespace MTPR.Agent.Presentation.Formatting;

/// <summary>
/// A part of a text that is written in one style.
/// </summary>
/// <param name="Text">The text, without the signs that gave it its style.</param>
/// <param name="Styles">The style.</param>
public sealed record FormattedSpan(string Text, FormattedStyles Styles = FormattedStyles.None);
