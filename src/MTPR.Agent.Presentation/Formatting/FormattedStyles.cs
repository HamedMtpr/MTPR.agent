namespace MTPR.Agent.Presentation.Formatting;

/// <summary>
/// How a part of a text is set apart from the rest of it.
/// </summary>
[Flags]
public enum FormattedStyles
{
    /// <summary>It is not set apart.</summary>
    None = 0,

    /// <summary>It is written in bold letters.</summary>
    Bold = 1,

    /// <summary>It is written in italic letters.</summary>
    Italic = 2,

    /// <summary>It is code, such as the name of a class or of a file.</summary>
    Code = 4,
}
