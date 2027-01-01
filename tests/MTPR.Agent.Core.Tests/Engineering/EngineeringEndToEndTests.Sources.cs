namespace MTPR.Agent.Core.Tests.Engineering;

public partial class EngineeringEndToEndTests
{
    private const string libraryProject =
        """
        <Project Sdk="Microsoft.NET.Sdk">
          <PropertyGroup>
            <TargetFramework>net10.0</TargetFramework>
            <ImplicitUsings>enable</ImplicitUsings>
            <Nullable>enable</Nullable>
          </PropertyGroup>
        </Project>
        """;

    private const string testProject =
        """
        <Project Sdk="Microsoft.NET.Sdk">
          <PropertyGroup>
            <TargetFramework>net10.0</TargetFramework>
            <IsTestProject>true</IsTestProject>
          </PropertyGroup>
          <ItemGroup>
            <PackageReference Include="Microsoft.NET.Test.Sdk" Version="18.12.0" />
            <PackageReference Include="xunit.v3" Version="3.2.2" />
            <PackageReference Include="xunit.runner.visualstudio" Version="3.1.4" />
            <PackageReference Include="coverlet.collector" Version="10.1.1" />
            <ProjectReference Include="../src/App.csproj" />
          </ItemGroup>
        </Project>
        """;

    // The discount is subtracted twice: two items of 100 with a discount of 10 percent cost 160 instead of 180.
    private const string calculatorWithBug =
        """
        namespace App;

        /// <summary>
        /// Calculates what an order costs.
        /// </summary>
        public static class PriceCalculator
        {
            /// <summary>
            /// Returns the total of a number of items after a discount in percent.
            /// </summary>
            public static decimal Total(decimal price, int quantity, int discountPercent)
            {
                var subtotal = price * quantity;
                var discount = subtotal * discountPercent / 100;

                return subtotal - discount - discount;
            }
        }
        """;

    private const string calculatorTests =
        """
        namespace App.Tests;

        public class PriceCalculatorTests
        {
            [Xunit.Fact]
            public void Total_Should_MultiplyThePriceByTheQuantity() => Xunit.Assert.Equal(200m, PriceCalculator.Total(100m, 2, 0));
        }
        """;

    private const string calculatorTestsWithReproduction =
        """
        namespace App.Tests;

        public class PriceCalculatorTests
        {
            [Xunit.Fact]
            public void Total_Should_MultiplyThePriceByTheQuantity() => Xunit.Assert.Equal(200m, PriceCalculator.Total(100m, 2, 0));

            [Xunit.Fact]
            public void Total_Should_ApplyTheDiscountOnce() => Xunit.Assert.Equal(180m, PriceCalculator.Total(100m, 2, 10));
        }
        """;

    private const string slugStatement = "title.ToLowerInvariant().Replace(' ', '-')";
    private const string slugStatementWithoutEffect = "title.Replace(' ', '-').ToLowerInvariant()";
    private const string slugStatementOfTheFix = "string.Join('-', title.ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries))";

    // Every space becomes a hyphen: two spaces between two words give two hyphens instead of one.
    private const string slugWithBug =
        $$"""
        namespace App;

        /// <summary>
        /// Writes a title as a part of an address.
        /// </summary>
        public static class Slug
        {
            /// <summary>
            /// Returns the words of a title in lower case with one hyphen between two of them.
            /// </summary>
            public static string Of(string title) => {{slugStatement}};
        }
        """;

    private const string slugTests =
        """
        namespace App.Tests;

        public class SlugTests
        {
            [Xunit.Theory]
            [Xunit.InlineData("The quick brown fox jumps over the lazy dog and sleeps well")]
            public void Of_Should_SeparateTheWordsByOneHyphen(string title) =>
                Xunit.Assert.Equal("the-quick-brown-fox-jumps-over-the-lazy-dog-and-sleeps-well", Slug.Of(title));
        }
        """;

    // The titles differ behind their fiftieth character, where the test runner cuts off what it shows of an argument.
    private const string slugTestsWithReproduction =
        """
        namespace App.Tests;

        public class SlugTests
        {
            [Xunit.Theory]
            [Xunit.InlineData("The quick brown fox jumps over the lazy dog and sleeps well")]
            [Xunit.InlineData("The quick brown fox jumps over the lazy dog and sleeps  well")]
            public void Of_Should_SeparateTheWordsByOneHyphen(string title) =>
                Xunit.Assert.Equal("the-quick-brown-fox-jumps-over-the-lazy-dog-and-sleeps-well", Slug.Of(title));
        }
        """;

    private const string shippingPrice = "private static decimal pricePerKilogram;";
    private const string shippingPriceOfTheFix = "private static decimal pricePerKilogram = 2m;";

    // The usual price is described and not set: the shipping costs nothing until somebody sets a price.
    private const string shippingWithBug =
        $$"""
        namespace App;

        /// <summary>
        /// Knows what the shipping of an order costs.
        /// </summary>
        public static class Shipping
        {
            {{shippingPrice}}

            /// <summary>
            /// Sets the price of a kilogram. It is 2 until another price is set.
            /// </summary>
            public static void SetPrice(decimal price) => pricePerKilogram = price;

            /// <summary>
            /// Returns what the shipping of a weight in kilograms costs.
            /// </summary>
            public static decimal Cost(decimal weight) => weight * pricePerKilogram;
        }
        """;

    // Without an order of its own, the test framework orders the tests of a class by values that say nothing to a reader.
    private const string orderByName =
        """
        using System;
        using System.Collections.Generic;
        using System.Linq;

        namespace App.Tests;

        public class ByName : Xunit.v3.ITestCaseOrderer
        {
            public IReadOnlyCollection<TTestCase> OrderTestCases<TTestCase>(IReadOnlyCollection<TTestCase> testCases)
                where TTestCase : notnull, Xunit.Sdk.ITestCase =>
                testCases.OrderBy(testCase => testCase.TestCaseDisplayName, StringComparer.Ordinal).ToList();
        }
        """;

    private const string shippingTests =
        """
        namespace App.Tests;

        [Xunit.TestCaseOrderer(typeof(ByName))]
        public class ShippingTests
        {
            [Xunit.Fact]
            public void Cost_Should_UseThePriceThatIsSet()
            {
                Shipping.SetPrice(2m);

                Xunit.Assert.Equal(6m, Shipping.Cost(3m));
            }
        }
        """;

    // The price of the first test is still there when the second one runs.
    private const string shippingTestsWithReproduction =
        """
        namespace App.Tests;

        [Xunit.TestCaseOrderer(typeof(ByName))]
        public class ShippingTests
        {
            [Xunit.Fact]
            public void Cost_Should_UseThePriceThatIsSet()
            {
                Shipping.SetPrice(2m);

                Xunit.Assert.Equal(6m, Shipping.Cost(3m));
            }

            [Xunit.Fact]
            public void Cost_Should_UseTheUsualPrice_BeforeOneIsSet() => Xunit.Assert.Equal(6m, Shipping.Cost(3m));
        }
        """;

    private const string calculator =
        """
        namespace App;

        /// <summary>
        /// Calculates what an order costs.
        /// </summary>
        public static class PriceCalculator
        {
            /// <summary>
            /// Returns the total of a number of items.
            /// </summary>
            public static decimal Total(decimal price, int quantity) => price * quantity;

            /// <summary>
            /// Returns what the shipping of a weight in kilograms costs.
            /// </summary>
            public static decimal Shipping(decimal weight)
            {
                if (weight > 20)
                {
                    return 15m;
                }

                return 5m;
            }
        }
        """;

    private const string invoice =
        """
        namespace App;

        /// <summary>
        /// Describes what a customer pays.
        /// </summary>
        public static class Invoice
        {
            /// <summary>
            /// Returns the line of an invoice for a number of items.
            /// </summary>
            public static string Describe(string item, decimal price, int quantity) =>
                $"{quantity} x {item}: {PriceCalculator.Total(price, quantity)}";
        }
        """;

    private const string pricingTests =
        """
        namespace App.Tests;

        public class PricingTests
        {
            [Xunit.Fact]
            public void Total_Should_MultiplyThePriceByTheQuantity() => Xunit.Assert.Equal(200m, PriceCalculator.Total(100m, 2));

            [Xunit.Fact]
            public void Describe_Should_ShowTheTotal() => Xunit.Assert.Equal("2 x pen: 6", Invoice.Describe("pen", 3m, 2));
        }
        """;

    // Tests of the same code in another project: more than the other tests, and none of them is one of those.
    private const string quantityTests =
        """
        namespace App.Tests;

        public class QuantityTests
        {
            [Xunit.Theory]
            [Xunit.InlineData(1, "100")]
            [Xunit.InlineData(2, "200")]
            [Xunit.InlineData(3, "300")]
            public void Total_Should_GrowWithTheQuantity(int quantity, string expected) => Xunit.Assert.Equal(expected, $"{PriceCalculator.Total(100m, quantity)}");
        }
        """;

    // The refactored tests with one test missing: the test of the total was dropped while the type was renamed.
    private const string pricingTestsWithALostTest =
        """
        namespace App.Tests;

        public class PricingTests
        {
            [Xunit.Fact]
            public void Describe_Should_ShowTheTotal() => Xunit.Assert.Equal("2 x pen: 6", Invoice.Describe("pen", 3m, 2));
        }
        """;

    private const string pricingTestsAfterTheRename =
        """
        namespace App.Tests;

        public class PricingTests
        {
            [Xunit.Fact]
            public void Total_Should_MultiplyThePriceByTheQuantity() => Xunit.Assert.Equal(200m, Pricing.Total(100m, 2));

            [Xunit.Fact]
            public void Describe_Should_ShowTheTotal() => Xunit.Assert.Equal("2 x pen: 6", Invoice.Describe("pen", 3m, 2));
        }
        """;
}
