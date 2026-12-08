using MTPR.Agent.Core.Knowledge;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Knowledge;

public sealed class TermTokenizerTests : UnitTest
{
    [Theory]
    [InlineData("read_async", "read async")]
    [InlineData("read async", "read async")]
    [InlineData("Read-Async!", "read async")]
    [InlineData("MTPR.Agent.Tool", "mtpr agent tool")]
    [InlineData("net10 M7 utf8", "net10 m7 utf8")]
    public void Tokenize_Should_SplitTextIntoLowerCaseWords(string text, string expected)
    {
        var actual = TermTokenizer.Tokenize(text);

        actual.Should().Equal(expected.Split(' '));
    }

    [Theory]
    [InlineData("ReadAsync", "read async readasync")]
    [InlineData("readAsync", "read async readasync")]
    [InlineData("XMLText", "xml text xmltext")]
    [InlineData("MSBuild", "ms build msbuild")]
    [InlineData("IToolIndex", "tool index itoolindex")]
    [InlineData("getHTTP2Client", "get http client gethttp2client")]
    public void Tokenize_Should_ReturnTheWordsOfAnIdentifier_AndTheIdentifierItself(string identifier, string expected)
    {
        var actual = TermTokenizer.Tokenize(identifier);

        actual.Should().Equal(expected.Split(' '));
    }

    [Theory]
    [InlineData("The parser parses files", "pars pars fil")]
    [InlineData("ProjectParser", "project pars projectpars")]
    [InlineData("Validation of validated tests", "validat validat test")]
    public void Tokenize_Should_ReturnTheStemOfEveryWord_SoThatTheFormsOfAWordAreOneTerm(string text, string expected)
    {
        var actual = TermTokenizer.Tokenize(text);

        actual.Should().Equal(expected.Split(' '));
    }

    [Fact]
    public void Tokenize_Should_DropCommonFunctionWords()
    {
        var actual = TermTokenizer.Tokenize("How is the order of an item paid, and by whom?");

        actual.Should().Equal("order", "item", "paid", "whom");
    }

    [Fact]
    public void Tokenize_Should_DropFunctionWordsInsideIdentifiers_AndKeepWordsThatContainThem()
    {
        var actual = TermTokenizer.Tokenize("island ToLocal IsValid");

        actual.Should().Equal("island", "local", "tolocal", "valid", "isvalid");
    }

    [Fact]
    public void Tokenize_Should_DropSingleCharacters()
    {
        var actual = TermTokenizer.Tokenize("a B 7 + cd");

        actual.Should().Equal("cd");
    }

    [Fact]
    public void Tokenize_Should_KeepWordsOfOtherScripts()
    {
        var actual = TermTokenizer.Tokenize("تست واحد، Größe");

        actual.Should().Equal("تست", "واحد", "größe");
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("+ - * / ( ) { }")]
    public void Tokenize_Should_ReturnNothing_When_TextHasNoWords(string text)
    {
        var actual = TermTokenizer.Tokenize(text);

        actual.Should().BeEmpty();
    }
}
