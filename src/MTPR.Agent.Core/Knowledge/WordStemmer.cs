using System.Text.RegularExpressions;

namespace MTPR.Agent.Core.Knowledge;

/// <summary>
/// Reduces a lower-case English word to the stem that its common forms share, so that a question finds an answer that uses another form:
/// <c>parses</c>, <c>parsed</c>, <c>parsing</c>, <c>parser</c> and <c>parse</c> all become <c>pars</c>.
/// The rules follow the way code is named: a type is named after what it does (<c>validator</c>, <c>execution</c>),
/// and a question names the action (<c>validate</c>, <c>execute</c>).
/// A stem is not a word. It is only compared with other stems, so a wrong stem costs a little relevance and nothing else.
/// Words with digits or with letters outside <c>a</c> to <c>z</c> keep their form.
/// </summary>
internal static partial class WordStemmer
{
    public static string Stem(string word)
    {
        var stem = pluralSuffix().Replace(pluralOfConsonantY().Replace(word, "y"), string.Empty);
        int length;

        // 'remembering' loses 'ing' and then 'er', as 'remember' does.
        do
        {
            length = stem.Length;
            stem = doubledConsonant().Replace(derivedForm().Replace(stem, string.Empty), "$1");
        }
        while (stem.Length < length);

        return finalY().Replace(finalE().Replace(stem, string.Empty), "i");
    }

    // 'entries' becomes 'entry'.
    [GeneratedRegex(@"(?<=[a-z]{2})ies$")]
    private static partial Regex pluralOfConsonantY();

    // 'classes' and 'matches' lose 'es'; 'types' loses 's'; 'class', 'status' and 'analysis' are no plurals.
    [GeneratedRegex(@"(?<=ss|x|z|ch|sh)es$|(?<=[a-z]{2}[^sui])s$")]
    private static partial Regex pluralSuffix();

    // 'parsing' and 'parsed' lose their ending when a syllable remains, so 'string' and 'need' keep theirs.
    // 'parser' and 'executor' lose their ending when four letters remain, so 'order', 'error' and 'user' keep theirs.
    // 'execution' and 'expression' lose 'ion' after 't' and 's' when four letters remain, so 'action' and 'region' keep theirs.
    [GeneratedRegex(@"(?<=^[a-z]*[aeiouy][a-z]*)(?<=[a-z]{2})(?:ing|(?<!e)ed)$|(?<=^[a-z]{4,})(?:er|or)$|(?<=^[a-z]{3,}[ts])ion$")]
    private static partial Regex derivedForm();

    // 'running' and 'scanner' double the last letter of 'run' and 'scan'. A word that ends with a double letter itself,
    // such as 'add' and 'diff', loses one as well, so that it meets 'added' and 'diffing'. 'call', 'pass' and 'buzz' keep theirs.
    [GeneratedRegex(@"(?<=^[a-z]*)([b-df-hjkmnp-rtv-y])\1$")]
    private static partial Regex doubledConsonant();

    // 'parse' becomes 'pars', as 'parsing' does; 'tree' keeps its ending.
    [GeneratedRegex(@"(?<=[a-z][^e])e$")]
    private static partial Regex finalE();

    // 'retry' becomes 'retri', as 'retried' does; 'key' keeps its ending.
    [GeneratedRegex(@"(?<=[a-z][^aeiou])y$")]
    private static partial Regex finalY();
}
