namespace MTPR.Agent.Core.Tests.Knowledge;

public partial class KnowledgeIntegrationTests
{
    private const string libraryProject =
        """
        <Project Sdk="Microsoft.NET.Sdk">
          <PropertyGroup>
            <TargetFramework>net10.0</TargetFramework>
          </PropertyGroup>
          <ItemGroup>
            <PackageReference Include="Humanizer.Core" Version="2.14.1" />
          </ItemGroup>
        </Project>
        """;

    private const string applicationProject =
        """
        <Project Sdk="Microsoft.NET.Sdk">
          <PropertyGroup>
            <OutputType>Exe</OutputType>
            <TargetFramework>net10.0</TargetFramework>
          </PropertyGroup>
          <ItemGroup>
            <ProjectReference Include="../Shop.Core/Shop.Core.csproj" />
          </ItemGroup>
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
            <ProjectReference Include="../../src/Shop.Core/Shop.Core.csproj" />
          </ItemGroup>
        </Project>
        """;

    private const string order =
        """
        namespace Shop.Orders;

        /// <summary>
        /// An order of a customer with its lines.
        /// </summary>
        public sealed record Order(string Customer, IReadOnlyList<OrderLine> Lines);

        public sealed record OrderLine(string Product, int Quantity, decimal UnitPrice);
        """;

    private const string orderValidator =
        """
        namespace Shop.Orders;

        /// <summary>
        /// Checks an order before it is accepted.
        /// </summary>
        public sealed class OrderValidator
        {
            /// <summary>
            /// Returns the reasons why an order cannot be accepted.
            /// </summary>
            public IReadOnlyList<string> Validate(Order order) =>
                order.Lines.Count == 0 ? ["An order needs at least one line."] : [];
        }
        """;

    private const string invoiceCalculator =
        """
        using Shop.Orders;

        namespace Shop.Billing;

        /// <summary>
        /// Calculates what a customer has to pay for an order.
        /// </summary>
        public static class InvoiceCalculator
        {
            /// <summary>
            /// Returns the total of an invoice including tax.
            /// </summary>
            public static decimal CalculateTotal(Order order, decimal taxRate) =>
                order.Lines.Sum(line => line.Quantity * line.UnitPrice) * (1 + taxRate);
        }
        """;

    private const string program =
        """
        using Shop.Billing;
        using Shop.Orders;

        namespace Shop.App;

        public static class Program
        {
            public static void Main()
            {
                var order = new Order("Ada", [new OrderLine("Tea", 2, 4.5m)]);

                Console.WriteLine(InvoiceCalculator.CalculateTotal(order, 0.09m));
            }
        }
        """;

    private const string orderValidatorTests =
        """
        using Shop.Orders;

        namespace Shop.Tests;

        public sealed class OrderValidatorTests
        {
            public void Validate_Should_RejectAnOrderWithoutLines()
            {
            }
        }
        """;

    private const string readme =
        """
        # Shop

        A sample shop.

        ## Building

        Run `dotnet build Shop.slnx` in the root of the repository.
        """;

    private const string payments =
        """
        # Payments

        ## Refunds

        A refund is approved by the shift lead. Refunds above 500 also need the approval of the store manager.

        ## Timeouts

        When the payment provider does not answer within ten seconds, the order stays open and the payment is retried once.
        """;

    private const string conventions =
        """
        # Conventions

        ## Tests

        A test method is named Method_Should_Behavior_When_Condition.
        """;

    private void createWorkspace()
    {
        write(workspace, "README.md", readme);
        write(workspace, "docs/payments.md", payments);
        write(workspace, "src/Shop.Core/Shop.Core.csproj", libraryProject);
        write(workspace, "src/Shop.Core/Orders/Order.cs", order);
        write(workspace, "src/Shop.Core/Orders/OrderValidator.cs", orderValidator);
        write(workspace, "src/Shop.Core/Billing/InvoiceCalculator.cs", invoiceCalculator);
        write(workspace, "src/Shop.App/Shop.App.csproj", applicationProject);
        write(workspace, "src/Shop.App/Program.cs", program);
        write(workspace, "tests/Shop.Core.Tests/Shop.Core.Tests.csproj", testProject);
        write(workspace, "tests/Shop.Core.Tests/OrderValidatorTests.cs", orderValidatorTests);
        write(handbook, "conventions.md", conventions);
    }

    private static void write(string directory, string relativePath, string content)
    {
        var path = Path.Combine(directory, relativePath);

        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
    }
}
