namespace Durations;

/// <summary>
/// Writes a duration as a person reads it.
/// </summary>
public static class DurationFormatter
{
    /// <summary>
    /// Formats a duration with its largest unit and the unit below it, such as "2d 3h", "1h 5m" or "45s".
    /// A unit that is zero is left out, and a duration below one second is "0s".
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The duration is negative.</exception>
    public static string Format(TimeSpan duration)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(duration, TimeSpan.Zero);

        (int Value, string Unit)[] parts =
        [
            (duration.Days, "d"),
            (duration.Hours, "h"),
            (duration.Minutes, "m"),
            (duration.Seconds, "s"),
        ];

        var shown = parts.SkipWhile(part => part.Value == 0).Take(2).Where(part => part.Value > 0).ToList();

        return shown.Count == 0 ? "0s" : string.Join(' ', shown.Select(part => $"{part.Value}{part.Unit}"));
    }
}
