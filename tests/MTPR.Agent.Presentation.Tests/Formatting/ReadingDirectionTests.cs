using MTPR.Agent.Presentation.Formatting;

namespace MTPR.Agent.Presentation.Tests.Formatting;

public sealed class ReadingDirectionTests
{
    [Theory]
    [InlineData("", false)]
    [InlineData("12 + 30 = 42", false)]
    [InlineData("The sample greets people.", false)]
    [InlineData("\u0633\u0644\u0627\u0645", true)]
    [InlineData("\u05E9\u05DC\u05D5\u05DD", true)]
    [InlineData("\uFEB3\uFEE0\uFE8E\uFEE1", true)]
    [InlineData("\uD83A\uDD00\uD83A\uDD01", true)]
    [InlineData("\uD802\uDC00", true)]
    [InlineData("\uFB1D", true)]
    [InlineData("\u4F60\u597D", false)]
    public void IsRightToLeft_Should_FollowTheScriptOfTheLetters(string text, bool expected) =>
        ReadingDirection.IsRightToLeft(text).Should().Be(expected);

    [Fact]
    public void IsRightToLeft_Should_CountTheLettersOfNames_AndNotOnlyTheFirstWord()
    {
        // Persian: "the class SampleService greets the people", which begins with a Latin name.
        const string persian = "SampleService \u0628\u0647 \u0645\u0631\u062F\u0645 \u0633\u0644\u0627\u0645 \u0645\u06CC\u200C\u06A9\u0646\u062F";

        ReadingDirection.IsRightToLeft(persian).Should().BeTrue();

        // A text about a Persian word is no Persian text.
        ReadingDirection.IsRightToLeft("The greeting \u0633\u0644\u0627\u0645 is written by the class SampleService of the sample.").Should().BeFalse();
    }

    [Theory]
    [InlineData("C# x", "C#> x")]
    [InlineData("C++, F#.", "C++>, F#>.")]
    [InlineData("(.NET) and ASP.NET", "(>.NET) and ASP.NET")]
    [InlineData("dotnet test --no-build", "dotnet test >--no-build")]
    [InlineData("/api and ~/work/ and @name", ">/api and >~/work/> and >@name")]
    [InlineData("Parse(), Parse(text, 3) and items[0]?", "Parse()>, Parse(text, 3) and items[0]>?")]
    [InlineData("Parse(text) and List<int>.", "Parse(text)> and List<int>>.")]
    [InlineData("Parse(items[0])", "Parse(items[0]>)")]
    [InlineData("a/b, 3*4 and (a word)", "a/b, 3*4 and (a word)")]
    [InlineData("... and - 3", "... and - 3")]
    public void KeepSigns_Should_KeepTheSignsAtTheEdgeOfAWordBesideIt(string text, string expected) =>
        ReadingDirection.KeepSigns(text).Replace('\u200E', '>').Should().Be(expected);

    [Theory]
    [InlineData("Greeter", "Greeter")]
    [InlineData("a", "a")]
    [InlineData("src/Greeter.cs", "src/Greeter.cs")]
    [InlineData("Greet()", "[Greet()]")]
    [InlineData("--no-build", "[--no-build]")]
    [InlineData(" ", "[ ]")]
    public void KeepCode_Should_SetCodeApart_WhenASignIsAtItsEdge(string code, string expected) =>
        ReadingDirection.KeepCode(code).Replace('\u2066', '[').Replace('\u2069', ']').Should().Be(expected);

    [Fact]
    public void Direction_Should_NeedAText()
    {
        var withoutText = () => ReadingDirection.IsRightToLeft(null!);
        var withoutSigns = () => ReadingDirection.KeepSigns(null!);
        var withoutCode = () => ReadingDirection.KeepCode("");

        withoutText.Should().Throw<ArgumentNullException>();
        withoutSigns.Should().Throw<ArgumentNullException>();
        withoutCode.Should().Throw<ArgumentException>();
    }
}
