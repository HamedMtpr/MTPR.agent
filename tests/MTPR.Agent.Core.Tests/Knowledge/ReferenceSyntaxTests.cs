using MTPR.Agent.Core.Knowledge;
using MTPR.Agent.Core.Models.Knowledge;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Knowledge;

public sealed class ReferenceSyntaxTests : UnitTest
{
    private const string path = "src/Shop/Invoice.cs";

    [Fact]
    public void Find_Should_TellHowTheNameOfATypeIsUsed()
    {
        const string source =
            """
            namespace Shop;

            public class Order { }

            [Order]
            public class Invoice : Order
            {
                private Order order = new Order();

                public Order Copy(object value) =>
                    value is Order ? (Order)value : Order.Create(typeof(Order), new Shop.Order(), new List<Order>());
            }
            """;

        var actual = find(source, "Order");

        actual.Select(reference => $"{reference.Line}: {reference.Role}").Should().Equal(
            "3: Declaration",
            "5: Type",
            "6: Type",
            "8: Type",
            "8: Creation",
            "10: Type",
            "11: Type",
            "11: Type",
            "11: Use",
            "11: Type",
            "11: Creation",
            "11: Type");
    }

    [Fact]
    public void Find_Should_TellHowTheNameOfAMemberIsUsed()
    {
        const string source =
            """
            class Service
            {
                void Validate(Order order) { }

                void Run(Order order, Service other)
                {
                    Validate(order);
                    this.Validate(order);
                    other?.Validate(order);
                    Action<Order> check = Validate;
                    var name = nameof(Validate);
                    var Validate = 1;
                }
            }
            """;

        var actual = find(source, "Validate");

        actual.Select(reference => $"{reference.Line}: {reference.Role}").Should().Equal(
            "3: Declaration",
            "7: Call",
            "8: Call",
            "9: Call",
            "10: Use",
            "11: Use",
            "12: Declaration");
    }

    [Fact]
    public void Find_Should_TreatAGenericNameLikeAName()
    {
        const string source =
            """
            class Parser
            {
                T Parse<T>(string text) => default;

                int Run() => Parse<int>("1") + this.Parse<int>("2");
            }
            """;

        var actual = find(source, "Parse");

        actual.Select(reference => $"{reference.Line}: {reference.Role}").Should().Equal("3: Declaration", "5: Call", "5: Call");
    }

    [Fact]
    public void Find_Should_TreatTheLeftSideOfAQualifiedNameAsAUse()
    {
        const string source =
            """
            using Shop.Orders;

            namespace Shop.Billing;

            class Invoice
            {
                Shop.Orders.Order order;
                int count = Shop.Orders.Order.Count;
            }
            """;

        var shop = find(source, "Shop");
        var orders = find(source, "Orders");

        shop.Select(reference => $"{reference.Line}: {reference.Role}").Should().Equal("1: Use", "3: Use", "7: Use", "8: Use");
        orders.Select(reference => $"{reference.Line}: {reference.Role}").Should().Equal("1: Use", "7: Use", "8: Use");
    }

    [Fact]
    public void Find_Should_NameTheMemberOrTheTypeAroundAPlace()
    {
        const string source =
            """
            using Shop;

            namespace Shop.Billing
            {
                namespace Internal
                {
                    class Outer
                    {
                        class Invoice
                        {
                            Order field = new Order();

                            Invoice(Order order) { }

                            Order Current => new Order();

                            Order Find() { return new Order(); }

                            event System.Action<Order> Changed { add { } remove { } }
                        }
                    }
                }
            }

            class Order { }
            """;

        var actual = find(source, "Order");

        actual.Select(reference => $"{reference.Line}: {reference.Container}").Distinct().Should().Equal(
            "11: Shop.Billing.Internal.Outer.Invoice",
            "13: Shop.Billing.Internal.Outer.Invoice.Invoice",
            "15: Shop.Billing.Internal.Outer.Invoice.Current",
            "17: Shop.Billing.Internal.Outer.Invoice.Find",
            "19: Shop.Billing.Internal.Outer.Invoice",
            "25: ");
    }

    [Fact]
    public void Find_Should_ContainADeclaration_InWhatEnclosesIt()
    {
        const string source =
            """
            namespace Shop;

            class Order
            {
                void Order2() { }

                void Pay(int Order2) { }
            }
            """;

        var type = find(source, "Order");
        var members = find(source, "Order2");

        type.Should().Equal(new SymbolReference(path, 3, SymbolReferenceRole.Declaration, "Shop", "class Order"));
        members.Select(reference => $"{reference.Line}: {reference.Role} in {reference.Container}").Should().Equal(
            "5: Declaration in Shop.Order",
            "7: Declaration in Shop.Order.Pay");
    }

    [Fact]
    public void Find_Should_FindOnlyTheIdentifierItself()
    {
        const string source =
            """
            // Order in a comment
            class Orders
            {
                string text = "Order in a string";
                OrderLine line;
                int @Order;
            }
            """;

        var actual = find(source, "Order");

        // A verbatim identifier is the same name with a prefix.
        actual.Should().Equal(new SymbolReference(path, 6, SymbolReferenceRole.Declaration, "Orders", "int @Order;"));
    }

    [Fact]
    public void Find_Should_FindAReferenceInADocumentationComment_InTheMemberThatItDocuments()
    {
        const string source =
            """
            class Invoice
            {
                /// <summary>Pays an <see cref="Order"/>.</summary>
                void Pay() { }
            }
            """;

        var actual = find(source, "Order");

        actual.Should().Equal(new SymbolReference(path, 3, SymbolReferenceRole.Use, "Invoice.Pay", "/// <summary>Pays an <see cref=\"Order\"/>.</summary>"));
    }

    [Fact]
    public void Find_Should_ReadAFileWithErrors_AsFarAsItCanBeParsed()
    {
        var actual = find("class Invoice { void Pay( { Order.Create(; } ", "Order");

        actual.Should().ContainSingle().Which.Line.Should().Be(1);
    }

    [Theory]
    [InlineData("")]
    [InlineData("class Invoice { }")]
    public void Find_Should_ReturnNothing_When_TheNameDoesNotOccur(string source)
    {
        find(source, "Order").Should().BeEmpty();
    }

    private static IReadOnlyList<SymbolReference> find(string source, string name) => ReferenceSyntax.Find(path, source, name);
}
