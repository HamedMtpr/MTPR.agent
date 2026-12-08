using MTPR.Agent.Core.Formatters;
using MTPR.Agent.Core.Models.Knowledge;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Knowledge;

public sealed class SymbolFormatterTests : UnitTest
{
    [Fact]
    public void Format_Should_ShowLocationKindNameSignatureAndSummary()
    {
        CodeSymbol[] symbols =
        [
            new("Pay", CodeSymbolKind.Method, "Order", "Shop", "src/Order.cs", 12, "public void Pay(Money amount)", "Pays the order."),
            new("Open", CodeSymbolKind.EnumMember, "Status", "", "src/Status.cs", 3, "Open", "")
        ];

        var actual = SymbolFormatter.Format(symbols, total: 2, skippedFiles: 0);

        actual.ReplaceLineEndings("\n").Split('\n').Should().Equal(
            "src/Order.cs:12: method Shop.Order.Pay",
            "    public void Pay(Money amount)",
            "    // Pays the order.",
            "src/Status.cs:3: enum_member Status.Open",
            "    Open");
    }

    [Fact]
    public void Format_Should_SayThatNothingWasFound_When_ThereAreNoSymbols()
    {
        var actual = SymbolFormatter.Format([], total: 0, skippedFiles: 0);

        actual.Should().Be("No symbols found.");
    }

    [Fact]
    public void Format_Should_CountTheSymbolsThatAreNotShown()
    {
        var actual = SymbolFormatter.Format([KnowledgeTestData.Symbol("Pay")], total: 4, skippedFiles: 0);

        actual.Should().EndWith("(3 more symbols; narrow the query, the kind or the path.)");
    }

    [Fact]
    public void Format_Should_CountTheFilesThatTheIndexDoesNotCover()
    {
        var actual = SymbolFormatter.Format([], total: 0, skippedFiles: 7);

        actual.ReplaceLineEndings("\n").Should().Be("No symbols found.\n(The index does not cover 7 C# files because of its limits.)");
    }

    [Theory]
    [InlineData(CodeSymbolKind.Class, "class")]
    [InlineData(CodeSymbolKind.RecordStruct, "record_struct")]
    [InlineData(CodeSymbolKind.EnumMember, "enum_member")]
    public void NameOf_Should_ReturnTheKindInSnakeCase(CodeSymbolKind kind, string expected)
    {
        SymbolFormatter.NameOf(kind).Should().Be(expected);
    }
}
