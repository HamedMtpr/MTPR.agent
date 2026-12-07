using System.Text.RegularExpressions;

namespace MTPR.Agent.Core.Knowledge;

/// <summary>
/// Splits text and identifiers into the terms that the relevance ranking compares.
/// <list type="bullet">
/// <item><c>ParseAsync</c>, <c>parse_async</c> and <c>parse async</c> yield the words <c>parse</c> and <c>async</c>.</item>
/// <item>An identifier of several words also yields itself, so that <c>msbuild</c> finds <c>MSBuild</c>.</item>
/// <item>The most common English function words are left out, because they say nothing about a subject.</item>
/// <item>Every word is reduced to its stem, so that <c>parse</c> finds <c>Parser</c> and <c>parsing</c>.</item>
/// </list>
/// </summary>
internal static partial class TermTokenizer
{
    private const int minWordCharacters = 2;

    private static readonly HashSet<string> functionWords = new(StringComparer.Ordinal)
    {
        "an", "the", "is", "are", "was", "were", "be", "of", "to", "in", "on", "at", "by", "for", "from", "with",
        "and", "or", "as", "it", "its", "this", "that", "how", "what", "when", "where", "which", "do", "does"
    };

    public static IReadOnlyList<string> Tokenize(string text) =>
    [
        .. identifier()
            .Matches(text)
            .SelectMany(match => wordsOf(match.Value))
            .Select(word => word.ToLowerInvariant())
            .Where(word => word.Length >= minWordCharacters && !functionWords.Contains(word))
            .Select(WordStemmer.Stem)
    ];

    private static IEnumerable<string> wordsOf(string identifier)
    {
        var words = wordInIdentifier().Matches(identifier).Select(match => match.Value).ToList();

        return words.Count > 1 ? words.Append(identifier) : words;
    }

    [GeneratedRegex(@"[\p{L}\p{Nd}]+")]
    private static partial Regex identifier();

    // An acronym in front of a capitalized word, a word with an optional capital, or a run of capitals.
    [GeneratedRegex(@"\p{Lu}+(?=\p{Lu}\p{Ll})|\p{Lu}?[\p{Ll}\p{Lo}\p{Lm}\p{Nd}]+|\p{Lu}+")]
    private static partial Regex wordInIdentifier();
}
