using MTPR.Agent.Core.Knowledge;
using MTPR.Agent.Core.Models.Knowledge;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Knowledge;

public sealed class CSharpSymbolParserTests : UnitTest
{
    private const string path = "src/Shop/Orders.cs";

    [Fact]
    public void Parse_Should_ListEveryKindOfDeclaration_WithItsNameAndLine()
    {
        const string source =
            """
            namespace Shop.Orders;

            public sealed class Order
            {
                private readonly int first, second;
                public event EventHandler? Changed, Closed;
                public Order(int id) { }
                public int Id { get; }
                public event EventHandler Paid { add { } remove { } }
                public void Pay() { }
            }

            public struct Money { }
            public interface IPayment { }
            public record Customer(string Name);
            public record struct Line(int Count);
            public enum Status { Open, Closed }
            public delegate void Notify(Order order);
            """;

        var actual = CSharpSymbolParser.Parse(path, source);

        actual.Path.Should().Be(path);
        actual.Symbols.Select(symbol => $"{symbol.Line}: {symbol.Kind} {symbol.QualifiedName}").Should().Equal(
            "3: Class Shop.Orders.Order",
            "5: Field Shop.Orders.Order.first",
            "5: Field Shop.Orders.Order.second",
            "6: Event Shop.Orders.Order.Changed",
            "6: Event Shop.Orders.Order.Closed",
            "7: Constructor Shop.Orders.Order.Order",
            "8: Property Shop.Orders.Order.Id",
            "9: Event Shop.Orders.Order.Paid",
            "10: Method Shop.Orders.Order.Pay",
            "13: Struct Shop.Orders.Money",
            "14: Interface Shop.Orders.IPayment",
            "15: Record Shop.Orders.Customer",
            "16: RecordStruct Shop.Orders.Line",
            "17: Enum Shop.Orders.Status",
            "17: EnumMember Shop.Orders.Status.Open",
            "17: EnumMember Shop.Orders.Status.Closed",
            "18: Delegate Shop.Orders.Notify");
        actual.Symbols.Should().OnlyContain(symbol => symbol.Path == path);
    }

    [Fact]
    public void Parse_Should_ReturnTheDeclarationWithoutItsBodyAsSignature()
    {
        const string source =
            """
            public abstract class Repository<T>(string name) : IDisposable
                where T : class
            {
                private const int limit = 100, retries = 3;
                public event EventHandler? Changed;
                protected Repository(string name, int size) : this(name) { }
                public string Name { get; } = name;
                public int Count => 0;
                public event EventHandler Saved { add { } remove { } }
                public async Task<T?> FindAsync(
                    int id,
                    CancellationToken cancellationToken) => null;
                public abstract void Save(T item);
                public void Dispose() { }
            }

            public record Point(int X, int Y);
            public enum Level : byte { Low = 1 }
            public delegate TResult Convert<in TInput, out TResult>(TInput input);
            """;

        var actual = CSharpSymbolParser.Parse(path, source);

        actual.Symbols.Select(symbol => symbol.Signature).Should().Equal(
            "public abstract class Repository<T>(string name) : IDisposable where T : class",
            "private const int limit",
            "private const int retries",
            "public event EventHandler? Changed",
            "protected Repository(string name, int size) : this(name)",
            "public string Name",
            "public int Count",
            "public event EventHandler Saved",
            "public async Task<T?> FindAsync(int id, CancellationToken cancellationToken)",
            "public abstract void Save(T item)",
            "public void Dispose()",
            "public record Point(int X, int Y)",
            "public enum Level : byte",
            "Low",
            "public delegate TResult Convert<in TInput, out TResult>(TInput input)");
    }

    [Fact]
    public void Parse_Should_LeaveAttributesOutOfTheSignature()
    {
        const string source =
            """
            [Serializable]
            public class Order
            {
                [Obsolete("Use Pay.")]
                [return: MaybeNull]
                public string Close() => "";
            }
            """;

        var actual = CSharpSymbolParser.Parse(path, source);

        actual.Symbols.Select(symbol => symbol.Signature).Should().Equal("public class Order", "public string Close()");
    }

    [Fact]
    public void Parse_Should_ShortenASignatureThatIsTooLong()
    {
        var parameters = string.Join(", ", Enumerable.Range(0, 60).Select(index => $"int parameter{index}"));

        var actual = CSharpSymbolParser.Parse(path, $"class C {{ void Long({parameters}) {{ }} }}");

        var signature = actual.Symbols.Single(symbol => symbol.Name == "Long").Signature;

        signature.Should().StartWith("void Long(int parameter0, int parameter1").And.EndWith(" [...]");
        signature.Should().HaveLength(306);
    }

    [Fact]
    public void Parse_Should_ReadTheSummaryOfTheDocumentationCommentOnOneLine()
    {
        const string source =
            """
            /// <summary>
            /// Reads an order &amp; returns <see cref="Order"/> or <see langword="null"/>.
            /// Uses <c>Find</c>   with the <paramref name="id"/>.
            /// </summary>
            /// <param name="id">The identifier.</param>
            public class Reader
            {
                /// <summary>Counts <see cref="Order">orders</see>.</summary>
                [Obsolete]
                public int Count() => 0;

                /// <param name="id">No summary here.</param>
                public void Read(int id) { }

                // An ordinary comment.
                public void Write() { }
            }
            """;

        var actual = CSharpSymbolParser.Parse(path, source);

        actual.Symbols.Select(symbol => $"{symbol.Name}: {symbol.Summary}").Should().Equal(
            "Reader: Reads an order & returns Order or null. Uses Find with the id.",
            "Count: Counts orders.",
            "Read: ",
            "Write: ");
    }

    [Fact]
    public void Parse_Should_JoinNestedNamespacesAndEnclosingTypes()
    {
        const string source =
            """
            namespace Shop
            {
                namespace Orders
                {
                    public class Order
                    {
                        public class Line
                        {
                            public enum Unit { Piece }
                        }
                    }
                }
            }

            class Global { }
            """;

        var actual = CSharpSymbolParser.Parse(path, source);

        actual.Symbols.Select(symbol => $"{symbol.Namespace}|{symbol.ContainingType}|{symbol.Name}").Should().Equal(
            "Shop.Orders||Order",
            "Shop.Orders|Order|Line",
            "Shop.Orders|Order.Line|Unit",
            "Shop.Orders|Order.Line.Unit|Piece",
            "||Global");
        actual.Symbols[^1].QualifiedName.Should().Be("Global");
    }

    [Fact]
    public void Parse_Should_ListImportedNamespaces_WithoutAliasesAndStaticImports()
    {
        const string source =
            """
            global using System.Text;
            using System.Linq;
            using System;
            using System.Linq;
            using static System.Math;
            using IO = System.IO;

            namespace Shop
            {
                using Shop.Orders;
            }
            """;

        var actual = CSharpSymbolParser.Parse(path, source);

        actual.Usings.Should().Equal("Shop.Orders", "System", "System.Linq", "System.Text");
    }

    [Fact]
    public void Parse_Should_LeaveOutDeclarationsWithoutAName()
    {
        const string source =
            """
            class { void Inner() { } }
            class Good { int Value; }
            """;

        var actual = CSharpSymbolParser.Parse(path, source);

        actual.Symbols.Select(symbol => symbol.Name).Should().Equal("Inner", "Good", "Value");
    }

    [Fact]
    public void Parse_Should_LeaveOutMembersThatHaveNoNameOfTheirOwn()
    {
        const string source =
            """
            class Money
            {
                public int this[int index] => index;
                public static Money operator +(Money left, Money right) => left;
                public static implicit operator int(Money money) => 0;
                ~Money() { }
                void Outer() { void Local() { } }
            }
            """;

        var actual = CSharpSymbolParser.Parse(path, source);

        actual.Symbols.Select(symbol => symbol.Name).Should().Equal("Money", "Outer");
    }

    [Fact]
    public void Parse_Should_ReturnNothing_When_FileIsEmpty()
    {
        var actual = CSharpSymbolParser.Parse(path, string.Empty);

        actual.Should().BeEquivalentTo(new SourceFileSymbols(path, [], []));
    }
}
