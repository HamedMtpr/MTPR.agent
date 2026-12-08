using MTPR.Agent.Core.Knowledge;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Knowledge;

public sealed class WordStemmerTests : UnitTest
{
    [Theory]
    [InlineData("pars", "parse parses parsed parsing parser parsers")]
    [InlineData("validat", "validate validates validated validating validator validators validation")]
    [InlineData("execut", "execute executes executed executing executor execution executions")]
    [InlineData("collect", "collect collects collected collecting collector collection")]
    [InlineData("build", "build builds building builder builders")]
    [InlineData("review", "review reviews reviewed reviewing reviewer")]
    [InlineData("express", "express expresses expressed expressing expression")]
    [InlineData("cach", "cache caches cached caching")]
    [InlineData("us", "use uses used using")]
    public void Stem_Should_ReturnOneStem_ForTheFormsOfAWord(string expected, string forms)
    {
        var actual = forms.Split(' ').ToDictionary(form => form, WordStemmer.Stem);

        actual.Should().OnlyContain(pair => pair.Value == expected);
    }

    [Theory]
    [InlineData("run", "run runs running runner runners")]
    [InlineData("scan", "scan scans scanned scanning scanner")]
    [InlineData("format", "format formats formatted formatting formatter")]
    [InlineData("log", "log logs logged logging logger")]
    [InlineData("ad", "add adds added adding")]
    [InlineData("dif", "diff diffs diffed diffing")]
    public void Stem_Should_ReturnOneStem_When_AFormDoublesTheLastLetter(string expected, string forms)
    {
        var actual = forms.Split(' ').ToDictionary(form => form, WordStemmer.Stem);

        actual.Should().OnlyContain(pair => pair.Value == expected);
    }

    [Theory]
    [InlineData("retri", "retry retries retried retrying")]
    [InlineData("notifi", "notify notifies notified notifying notifier")]
    [InlineData("entri", "entry entries")]
    [InlineData("dependenci", "dependency dependencies")]
    public void Stem_Should_ReturnOneStem_When_AFormReplacesTheLastLetter(string expected, string forms)
    {
        var actual = forms.Split(' ').ToDictionary(form => form, WordStemmer.Stem);

        actual.Should().OnlyContain(pair => pair.Value == expected);
    }

    [Theory]
    [InlineData("types", "typ")]
    [InlineData("files", "fil")]
    [InlineData("tests", "test")]
    [InlineData("classes", "class")]
    [InlineData("matches", "match")]
    [InlineData("boxes", "box")]
    public void Stem_Should_ReturnTheStemOfTheSingular_When_WordIsAPlural(string plural, string expected)
    {
        var actual = WordStemmer.Stem(plural);

        actual.Should().Be(expected);
    }

    [Theory]
    [InlineData("remembering", "rememb")]
    [InlineData("remember", "rememb")]
    [InlineData("renderers", "rend")]
    [InlineData("render", "rend")]
    [InlineData("embedded", "emb")]
    [InlineData("embed", "emb")]
    public void Stem_Should_RemoveSeveralEndings_OneAfterTheOther(string word, string expected)
    {
        var actual = WordStemmer.Stem(word);

        actual.Should().Be(expected);
    }

    [Theory]
    [InlineData("class")]
    [InlineData("process")]
    [InlineData("status")]
    [InlineData("analysis")]
    [InlineData("has")]
    [InlineData("bus")]
    [InlineData("string")]
    [InlineData("thing")]
    [InlineData("need")]
    [InlineData("speed")]
    [InlineData("red")]
    [InlineData("order")]
    [InlineData("error")]
    [InlineData("user")]
    [InlineData("action")]
    [InlineData("region")]
    [InlineData("option")]
    [InlineData("call")]
    [InlineData("pass")]
    [InlineData("buzz")]
    [InlineData("tree")]
    [InlineData("key")]
    [InlineData("test")]
    public void Stem_Should_KeepTheWord_When_ItOnlyLooksLikeAnotherForm(string word)
    {
        var actual = WordStemmer.Stem(word);

        actual.Should().Be(word);
    }

    [Theory]
    [InlineData("form", "format")]
    [InlineData("use", "user")]
    [InlineData("order", "ordinal")]
    [InlineData("test", "text")]
    [InlineData("valid", "value")]
    public void Stem_Should_KeepDifferentWordsApart(string first, string second)
    {
        var actual = WordStemmer.Stem(first);

        actual.Should().NotBe(WordStemmer.Stem(second));
    }

    [Theory]
    [InlineData("net10")]
    [InlineData("utf8")]
    [InlineData("sha256ed")]
    [InlineData("größer")]
    [InlineData("größe")]
    [InlineData("تست")]
    [InlineData("")]
    public void Stem_Should_KeepTheWord_When_ItIsNotAnEnglishWord(string word)
    {
        var actual = WordStemmer.Stem(word);

        actual.Should().Be(word);
    }
}
