using System.Globalization;
using MTPR.Agent.Core.Models.Knowledge;

namespace MTPR.Agent.Core.Formatters;

/// <summary>
/// Renders remembered entries as text for the language model.
/// </summary>
internal static class MemoryFormatter
{
    public static string Format(IEnumerable<MemoryEntry> entries) =>
        string.Join(
            $"{Environment.NewLine}{Environment.NewLine}",
            entries.Select(entry => string.Create(
                CultureInfo.InvariantCulture,
                $"[{entry.CreatedAt.UtcDateTime:yyyy-MM-dd} {entry.Kind.ToString().ToLowerInvariant()}] {entry.Title}{Environment.NewLine}{entry.Content}")));
}
