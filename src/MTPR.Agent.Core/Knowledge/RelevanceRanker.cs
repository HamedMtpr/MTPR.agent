namespace MTPR.Agent.Core.Knowledge;

/// <summary>
/// Orders texts by their relevance for a question with the BM25 formula: a word counts more when few texts contain it,
/// repeating a word adds less and less, and long texts get no advantage over short ones.
/// </summary>
internal static class RelevanceRanker
{
    private const double saturation = 1.2;
    private const double lengthWeight = 0.75;

    /// <returns>The items that contain at least one word of the query, the most relevant first.</returns>
    public static IReadOnlyList<T> Rank<T>(IReadOnlyList<T> items, Func<T, string> textOf, string query, int limit) =>
        Rank(items, textOf, static _ => 1, query, limit);

    /// <param name="items">The items to order.</param>
    /// <param name="textOf">Returns the text that describes an item.</param>
    /// <param name="weightOf">Returns the factor by which the relevance of an item is multiplied.</param>
    /// <param name="query">The question or the search words.</param>
    /// <param name="limit">The upper bound on returned items.</param>
    /// <returns>The items that contain at least one word of the query, the most relevant first.</returns>
    public static IReadOnlyList<T> Rank<T>(
        IReadOnlyList<T> items,
        Func<T, string> textOf,
        Func<T, double> weightOf,
        string query,
        int limit)
    {
        var queryTerms = TermTokenizer.Tokenize(query).Distinct(StringComparer.Ordinal).ToList();
        var documents = items.Select(item => TermTokenizer.Tokenize(textOf(item))).Select(toDocument).ToList();
        var averageLength = Math.Max(1, documents.Select(document => (double)document.Length).DefaultIfEmpty().Average());
        var termWeights = queryTerms.ToDictionary(
            term => term,
            term => rarityOf(documents.Count, documents.Count(document => document.Counts.ContainsKey(term))),
            StringComparer.Ordinal);

        return
        [
            .. documents
                .Select((document, index) => (
                    Index: index,
                    Score: weightOf(items[index]) * queryTerms.Sum(term => scoreOf(document, term, termWeights[term], averageLength))))
                .Where(entry => entry.Score > 0)
                .OrderByDescending(entry => entry.Score)
                .ThenBy(entry => entry.Index)
                .Take(limit)
                .Select(entry => items[entry.Index])
        ];
    }

    private static Document toDocument(IReadOnlyList<string> terms) =>
        new(terms.CountBy(term => term, StringComparer.Ordinal).ToDictionary(StringComparer.Ordinal), terms.Count);

    private static double rarityOf(int documents, int containing) =>
        Math.Log(1 + ((documents - containing + 0.5) / (containing + 0.5)));

    private static double scoreOf(Document document, string term, double rarity, double averageLength)
    {
        double frequency = document.Counts.GetValueOrDefault(term);
        var lengthFactor = 1 - lengthWeight + (lengthWeight * document.Length / averageLength);

        return rarity * frequency * (saturation + 1) / (frequency + (saturation * lengthFactor));
    }

    private sealed record Document(Dictionary<string, int> Counts, int Length);
}
