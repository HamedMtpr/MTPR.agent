namespace MTPR.Agent.Core.Tests.Knowledge;

public partial class RetrievalQualityTests
{
    // The questions use other forms of the words than the answers do: 'retry' asks for 'retried', 'approves' for 'approved'.
    private static readonly (string Question, string Answer)[] documentationQuestions =
    [
        ("How do I run the unit tests locally?", "docs/building.md:7: Building > Running the tests"),
        ("Which tools must I install to build the solution?", "docs/building.md:3: Building > Prerequisites"),
        ("Which operating systems are covered by the continuous integration?", "docs/building.md:11: Building > Continuous integration"),
        ("Who approves refunds?", "docs/payments.md:7: Payments > Refunds"),
        ("How many times do we retry a payment?", "docs/payments.md:11: Payments > Timeouts"),
        ("How do we choose the payment provider?", "docs/payments.md:3: Payments > Providers"),
        ("Where do we store invoices?", "docs/architecture.md:9: Architecture > Storage"),
        ("How do modules exchange messages?", "docs/architecture.md:13: Architecture > Messaging"),
        ("How do we deploy a release?", "docs/operations.md:3: Operations > Deployment"),
        ("What do we log for each request?", "docs/operations.md:7: Operations > Logging"),
        ("How long do we keep database backups?", "docs/operations.md:11: Operations > Backups"),
        ("How should commit messages be formatted?", "docs/conventions.md:7: Conventions > Commits"),
        ("What is the naming rule for test methods?", "docs/conventions.md:3: Conventions > Naming"),
        ("Who has to review my changes before merging?", "docs/conventions.md:11: Conventions > Reviews")
    ];

    // The descriptions name the action, and the code is named after what performs it: 'validating' asks for 'OrderValidator'.
    private static readonly (string Question, string Answer)[] codeQuestions =
    [
        ("calculating the invoice total including taxes", "src/Shop/Billing/InvoiceCalculator.cs:13: method Shop.Billing.InvoiceCalculator.CalculateTotal"),
        ("discounting prices", "src/Shop/Billing/InvoiceCalculator.cs:19: method Shop.Billing.InvoiceCalculator.ApplyDiscount"),
        ("parsing money amounts", "src/Shop/Billing/MoneyParser.cs:11: method Shop.Billing.MoneyParser.Parse"),
        ("validating orders", "src/Shop/Orders/OrderValidator.cs:"),
        ("loading orders by number", "src/Shop/Orders/IOrderRepository.cs:11: method Shop.Orders.IOrderRepository.FindByNumberAsync"),
        ("retrying failed payments", "src/Shop/Payments/PaymentRetryPolicy.cs:11: method Shop.Payments.PaymentRetryPolicy.ShouldRetry"),
        ("approving refunds", "src/Shop/Payments/RefundService.cs:11: method Shop.Payments.RefundService.RequestRefundAsync"),
        ("sending emails to customers", "src/Shop/Notifications/EmailNotifier.cs:11: method Shop.Notifications.EmailNotifier.NotifyAsync"),
        ("finding customers by their email address", "src/Shop/Customers/ICustomerRepository.cs:11: method Shop.Customers.ICustomerRepository.FindByEmailAsync"),
        ("reserving stock", "src/Shop/Inventory/StockLevel.cs:11: method Shop.Inventory.StockLevel.Reserve")
    ];

    private static readonly (string Path, string Content)[] corpus =
    [
        ("docs/architecture.md",
            """
            # Architecture

            The shop is a modular monolith. Every module owns its data and exposes a small public interface.

            ## Modules

            The modules are Orders, Billing, Inventory and Notifications. A module never reads the tables of another module.

            ## Storage

            Orders and invoices are stored in PostgreSQL. Product images are stored in object storage and are referenced by their key.

            ## Messaging

            Modules talk to each other through domain events on an in-process bus. An event is delivered at least once, so every handler must be idempotent.
            """),
        ("docs/payments.md",
            """
            # Payments

            ## Providers

            Card payments go through the payment provider configured per country. The provider is chosen when the checkout starts.

            ## Refunds

            A refund is approved by the shift lead. Refunds above 500 also need the approval of the store manager.

            ## Timeouts

            When the payment provider does not answer within ten seconds, the order stays open and the payment is retried once.
            """),
        ("docs/operations.md",
            """
            # Operations

            ## Deployment

            A release is deployed to production by the release pipeline after the staging checks pass. A deployment can be rolled back with one click.

            ## Logging

            Every request writes one structured log entry with the order number, the duration and the outcome. Personal data is never logged.

            ## Backups

            The database is backed up every night and the backups are kept for thirty days.
            """),
        ("docs/conventions.md",
            """
            # Conventions

            ## Naming

            A test method is named Method_Should_Behavior_When_Condition. Private members use camelCase without an underscore.

            ## Commits

            A commit message has the form type(scope): summary, followed by a body that explains why the change was made.

            ## Reviews

            Every change is reviewed by a second developer before it is merged. The reviewer checks the tests first.
            """),
        ("docs/building.md",
            """
            # Building

            ## Prerequisites

            Install the .NET SDK 10 and Docker before building the solution.

            ## Running the tests

            Run dotnet test in the root of the repository. The integration tests need a running database container.

            ## Continuous integration

            Every push builds the solution and runs the tests on Linux, Windows and macOS. A pull request cannot be merged while a job fails.
            """),
        ("src/Shop/Billing/InvoiceCalculator.cs",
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

                /// <summary>
                /// Reduces the price of every line by a percentage.
                /// </summary>
                public static Order ApplyDiscount(Order order, decimal percentage) =>
                    order with { Lines = [.. order.Lines.Select(line => line with { UnitPrice = line.UnitPrice * (1 - (percentage / 100)) })] };
            }
            """),
        ("src/Shop/Billing/MoneyParser.cs",
            """
            namespace Shop.Billing;

            /// <summary>
            /// Understands amounts as users type them.
            /// </summary>
            public static class MoneyParser
            {
                /// <summary>
                /// Reads an amount of money such as '12.50 EUR' from text.
                /// </summary>
                public static decimal Parse(string text) =>
                    decimal.Parse(text.Split(' ')[0], System.Globalization.CultureInfo.InvariantCulture);
            }
            """),
        ("src/Shop/Orders/Order.cs",
            """
            namespace Shop.Orders;

            /// <summary>
            /// An order of a customer with its lines.
            /// </summary>
            public sealed record Order(string Number, string Customer, IReadOnlyList<OrderLine> Lines);

            /// <summary>
            /// One product of an order with its quantity and its price.
            /// </summary>
            public sealed record OrderLine(string Product, int Quantity, decimal UnitPrice);
            """),
        ("src/Shop/Orders/OrderValidator.cs",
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
            """),
        ("src/Shop/Orders/IOrderRepository.cs",
            """
            namespace Shop.Orders;

            /// <summary>
            /// Keeps the orders.
            /// </summary>
            public interface IOrderRepository
            {
                /// <summary>
                /// Loads an order by its number.
                /// </summary>
                Task<Order?> FindByNumberAsync(string number, CancellationToken cancellationToken);

                /// <summary>
                /// Stores an order.
                /// </summary>
                Task SaveAsync(Order order, CancellationToken cancellationToken);
            }
            """),
        ("src/Shop/Payments/PaymentRetryPolicy.cs",
            """
            namespace Shop.Payments;

            /// <summary>
            /// Limits how often a payment is attempted.
            /// </summary>
            public sealed class PaymentRetryPolicy(int maxAttempts)
            {
                /// <summary>
                /// Decides whether a failed payment is tried again.
                /// </summary>
                public bool ShouldRetry(int attempt, Exception failure) =>
                    attempt < maxAttempts && failure is TimeoutException;
            }
            """),
        ("src/Shop/Payments/RefundService.cs",
            """
            namespace Shop.Payments;

            /// <summary>
            /// Pays money back to a customer.
            /// </summary>
            public sealed class RefundService
            {
                /// <summary>
                /// Asks the shift lead to approve a refund.
                /// </summary>
                public Task RequestRefundAsync(string orderNumber, decimal amount, CancellationToken cancellationToken) =>
                    Task.CompletedTask;
            }
            """),
        ("src/Shop/Notifications/EmailNotifier.cs",
            """
            namespace Shop.Notifications;

            /// <summary>
            /// Tells customers what happened to their orders.
            /// </summary>
            public sealed class EmailNotifier
            {
                /// <summary>
                /// Sends an email to a customer.
                /// </summary>
                public Task NotifyAsync(string customer, string subject, CancellationToken cancellationToken) =>
                    Task.CompletedTask;
            }
            """),
        ("src/Shop/Customers/ICustomerRepository.cs",
            """
            namespace Shop.Customers;

            /// <summary>
            /// Keeps the customers.
            /// </summary>
            public interface ICustomerRepository
            {
                /// <summary>
                /// Loads the customer with an email address.
                /// </summary>
                Task<string?> FindByEmailAsync(string email, CancellationToken cancellationToken);
            }
            """),
        ("src/Shop/Inventory/StockLevel.cs",
            """
            namespace Shop.Inventory;

            /// <summary>
            /// The number of items of a product that can still be sold.
            /// </summary>
            public sealed class StockLevel(int available)
            {
                /// <summary>
                /// Takes items out of the available stock for an order.
                /// </summary>
                public bool Reserve(int quantity) => quantity <= available;
            }
            """),
        ("tests/Shop.Tests/InvoiceCalculatorTests.cs",
            """
            namespace Shop.Tests;

            public sealed class InvoiceCalculatorTests
            {
                public void CalculateTotal_Should_IncludeTax_When_TaxRateIsGiven()
                {
                }

                public void ApplyDiscount_Should_ReduceThePriceOfEveryLine()
                {
                }
            }
            """),
        ("tests/Shop.Tests/RefundServiceTests.cs",
            """
            namespace Shop.Tests;

            public sealed class RefundServiceTests
            {
                public void RequestRefundAsync_Should_AskTheShiftLead_When_ARefundIsRequested()
                {
                }
            }
            """)
    ];

    private void createCorpus()
    {
        foreach (var (path, content) in corpus)
        {
            var fullPath = Path.Combine(root, path);

            Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
            File.WriteAllText(fullPath, content);
        }
    }
}
