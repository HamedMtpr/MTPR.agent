using System.Text.Json;
using MTPR.Agent.Core.Executors;
using MTPR.Agent.Core.Factories;
using MTPR.Agent.Core.Knowledge;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Models.Agents;
using MTPR.Agent.Core.Options;
using MTPR.Agent.Core.Policies;
using MTPR.Agent.Core.Tests.TestDoubles;
using MTPR.Agent.Core.Validators;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Knowledge;

/// <summary>
/// Runs the workspace knowledge as a host composes it: a workspace on disk, the indexes and the memory of the production factory,
/// and their tools called through the tool registry and the tool executor of the agent.
/// </summary>
public sealed partial class KnowledgeIntegrationTests : IntegrationTest, IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "mtpr-knowledge-" + Guid.NewGuid().ToString("N"));
    private readonly SpyAgentLogger logger = new();
    private readonly FixedTimeProvider time = new(KnowledgeTestData.Today);

    public KnowledgeIntegrationTests()
    {
        createWorkspace();
    }

    private string workspace => Path.Combine(root, "workspace");

    private string handbook => Path.Combine(root, "handbook");

    private string memoryFile => Path.Combine(root, "state", "memory.json");

    public void Dispose()
    {
        Directory.Delete(root, recursive: true);
    }

    [Fact]
    public async Task KnowledgeTools_AnswerQuestionsAboutTheWorkspace_ThroughTheToolExecutorOfTheAgent()
    {
        var executor = createExecutor(createKnowledge());

        var found = await executor.ExecuteAsync(call("find_symbols", """{ "query": "OrderValidator" }"""), TestContext.Current.CancellationToken);
        var searched = await executor.ExecuteAsync(call("search_code", """{ "query": "total of an invoice including tax" }"""), TestContext.Current.CancellationToken);
        var documented = await executor.ExecuteAsync(call("search_documentation", """{ "query": "Who approves a refund?" }"""), TestContext.Current.CancellationToken);
        var graph = await executor.ExecuteAsync(call("get_dependency_graph", """{ "project": "Shop.Core" }"""), TestContext.Current.CancellationToken);
        var architecture = await executor.ExecuteAsync(call("describe_architecture", "{}"), TestContext.Current.CancellationToken);

        // A known name leads to its declaration, with the signature and the documentation comment; test code comes last.
        textOf(found).Should().Be(
            """
            src/Shop.Core/Orders/OrderValidator.cs:6: class Shop.Orders.OrderValidator
                public sealed class OrderValidator
                // Checks an order before it is accepted.
            tests/Shop.Core.Tests/OrderValidatorTests.cs:5: class Shop.Tests.OrderValidatorTests
                public sealed class OrderValidatorTests
            """.ReplaceLineEndings("\n"));

        // A description leads to the declaration although it names neither the type nor the method.
        textOf(searched).Should().StartWith(
            """
            src/Shop.Core/Billing/InvoiceCalculator.cs:13: method Shop.Billing.InvoiceCalculator.CalculateTotal
                public static decimal CalculateTotal(Order order, decimal taxRate)
                // Returns the total of an invoice including tax.
            """.ReplaceLineEndings("\n"));

        // A question leads to the section of the documentation that answers it, with the place where the agent can read on.
        textOf(documented).Should().Be(
            """
            docs/payments.md:3: Payments > Refunds
            A refund is approved by the shift lead. Refunds above 500 also need the approval of the store manager.
            """.ReplaceLineEndings("\n"));

        // The projects that a change of the library affects are its transitive dependents.
        var project = JsonElement.Parse(graph.Content);

        graph.Status.Should().Be(ToolStatus.Succeeded);
        project.GetProperty("layer").GetInt32().Should().Be(0);
        project.GetProperty("packages").EnumerateArray().Select(package => package.GetString()).Should().Equal("Humanizer.Core");
        project.GetProperty("transitiveDependents").EnumerateArray().Select(dependent => dependent.GetString())
            .Should().Equal("src/Shop.App/Shop.App.csproj", "tests/Shop.Core.Tests/Shop.Core.Tests.csproj");

        textOf(architecture).Should().Be(
            """
            Projects, dependencies first:
            - Shop.Core (library, net10.0) at src/Shop.Core/Shop.Core.csproj
              packages: Humanizer.Core
            - Shop.App (executable, net10.0) at src/Shop.App/Shop.App.csproj
              depends on: Shop.Core
            - Shop.Core.Tests (test, net10.0) at tests/Shop.Core.Tests/Shop.Core.Tests.csproj
              depends on: Shop.Core
            Namespaces:
            - Shop.App: 1 types in Shop.App; uses Shop.Billing, Shop.Orders
            - Shop.Billing: 1 types in Shop.Core; uses Shop.Orders
            - Shop.Orders: 3 types in Shop.Core
            - Shop.Tests: 1 types in Shop.Core.Tests; uses Shop.Orders
            """.ReplaceLineEndings("\n"));
    }

    [Fact]
    public async Task Indexes_FollowTheChangesOfTheAgent_WithoutBeingRebuilt()
    {
        var executor = createExecutor(createKnowledge());
        const string refund = "src/Shop.Core/Billing/Refund.cs";

        var before = await executor.ExecuteAsync(call("find_symbols", """{ "query": "Refund" }"""), TestContext.Current.CancellationToken);
        var created = await executor.ExecuteAsync(
            call("write_file", JsonSerializer.Serialize(new { path = refund, content = "namespace Shop.Billing;\n\npublic sealed record Refund(decimal Amount);\n" })),
            TestContext.Current.CancellationToken);
        var afterCreation = await executor.ExecuteAsync(call("find_symbols", """{ "query": "Refund" }"""), TestContext.Current.CancellationToken);
        var changed = await executor.ExecuteAsync(
            call("write_file", JsonSerializer.Serialize(new { path = refund, content = "namespace Shop.Billing;\n\npublic sealed record Refund(decimal Amount, string Reason);\n" })),
            TestContext.Current.CancellationToken);
        var afterChange = await executor.ExecuteAsync(call("find_symbols", """{ "query": "Refund" }"""), TestContext.Current.CancellationToken);
        var architecture = await executor.ExecuteAsync(call("describe_architecture", "{}"), TestContext.Current.CancellationToken);

        File.Delete(Path.Combine(workspace, refund));
        await File.WriteAllTextAsync(
            Path.Combine(workspace, "docs", "payments.md"),
            "# Payments\n\n## Refunds\n\nA refund is approved by the store manager only.\n",
            TestContext.Current.CancellationToken);

        var afterDeletion = await executor.ExecuteAsync(call("find_symbols", """{ "query": "Refund" }"""), TestContext.Current.CancellationToken);
        var documented = await executor.ExecuteAsync(call("search_documentation", """{ "query": "refund" }"""), TestContext.Current.CancellationToken);

        created.Status.Should().Be(ToolStatus.Succeeded, created.Content);
        changed.Status.Should().Be(ToolStatus.Succeeded, changed.Content);
        textOf(before).Should().Be("No symbols found.");
        textOf(afterCreation).Should().Be($"{refund}:3: record Shop.Billing.Refund\n    public sealed record Refund(decimal Amount)");
        textOf(afterChange).Should().Be($"{refund}:3: record Shop.Billing.Refund\n    public sealed record Refund(decimal Amount, string Reason)");
        textOf(architecture).Should().Contain("- Shop.Billing: 2 types in Shop.Core; uses Shop.Orders");
        textOf(afterDeletion).Should().Be("No symbols found.");
        textOf(documented).Should().Be("docs/payments.md:3: Payments > Refunds\nA refund is approved by the store manager only.");
    }

    [Fact]
    public async Task Memory_OutlivesTheProcess_AndIsOfferedToLaterRuns()
    {
        var first = createKnowledge(new KnowledgeOptions(memoryFile: memoryFile, timeProvider: time));
        var remembered = await createExecutor(first).ExecuteAsync(
            call("remember", """{ "title": "Test command", "content": "Run the tests with dotnet test Shop.slnx." }"""),
            TestContext.Current.CancellationToken);

        time.Now = KnowledgeTestData.Today.AddDays(1);
        await first.RunJournal!.RecordAsync(
            new AgentTask("Add a discount to the invoice"),
            new AgentResult(AgentStatus.Succeeded, "The discount was added to InvoiceCalculator.", 6),
            TestContext.Current.CancellationToken);

        // A later process knows nothing but the memory file.
        var second = createKnowledge(new KnowledgeOptions(memoryFile: memoryFile, timeProvider: time));
        var executor = createExecutor(second);
        var recalled = await executor.ExecuteAsync(call("recall", """{ "query": "How do I run the tests?" }"""), TestContext.Current.CancellationToken);
        var latest = await executor.ExecuteAsync(call("recall", "{}"), TestContext.Current.CancellationToken);
        var context = await second.ContextBuilder.BuildAsync(new AgentTask("Add a surcharge to the invoice"), TestContext.Current.CancellationToken);

        const string note = "[2026-12-07 note] Test command\nRun the tests with dotnet test Shop.slnx.";
        const string run = "[2026-12-08 run] Add a discount to the invoice\nSucceeded: The discount was added to InvoiceCalculator.";

        remembered.Should().Be(new ToolResult("call-1", ToolStatus.Succeeded, "Remembered: Test command"));
        textOf(recalled).Should().Be(note);
        textOf(latest).Should().Be($"{run}\n\n{note}");

        // The run that resembles the task comes first, and the latest entries follow.
        context.ReplaceLineEndings("\n").Should().EndWith($"## Memory\n{run}\n\n{note}");
        logger.Events.Select(agentEvent => agentEvent.Kind).Should().Equal(AgentEventKind.KnowledgeContextProvided);
    }

    [Fact]
    public async Task ArgumentsOfKnowledgeTools_AreValidated_AndTheSearchStaysInsideTheWorkspace()
    {
        var executor = createExecutor(createKnowledge());

        var unknownKind = await executor.ExecuteAsync(call("find_symbols", """{ "kind": "banana" }"""), TestContext.Current.CancellationToken);
        var missingQuery = await executor.ExecuteAsync(call("search_code", "{}"), TestContext.Current.CancellationToken);
        var outside = await executor.ExecuteAsync(call("find_symbols", """{ "path": "../handbook" }"""), TestContext.Current.CancellationToken);
        var unknownProject = await executor.ExecuteAsync(call("get_dependency_graph", """{ "project": "Shop.Web" }"""), TestContext.Current.CancellationToken);

        unknownKind.Status.Should().Be(ToolStatus.Failed);
        unknownKind.Content.Should().StartWith("Invalid arguments:");
        missingQuery.Status.Should().Be(ToolStatus.Failed);
        missingQuery.Content.Should().StartWith("Invalid arguments:").And.Contain("required property 'query' is missing");
        outside.Status.Should().Be(ToolStatus.Denied);
        unknownProject.Should().Be(new ToolResult(
            "call-1",
            ToolStatus.Failed,
            "Project 'Shop.Web' was not found. Known projects: Shop.Core, Shop.App, Shop.Core.Tests"));
    }

    [Fact]
    public async Task KnowledgeDirectory_OutsideTheWorkspace_IsSearchedTogetherWithTheWorkspace()
    {
        const string question = """{ "query": "How is a test method named?" }""";
        var withHandbook = createExecutor(createKnowledge(new KnowledgeOptions([handbook])));
        var withoutHandbook = createExecutor(createKnowledge());

        var found = await withHandbook.ExecuteAsync(call("search_documentation", question), TestContext.Current.CancellationToken);
        var missed = await withoutHandbook.ExecuteAsync(call("search_documentation", question), TestContext.Current.CancellationToken);

        // A file outside the workspace is named by its absolute path, because a relative path would point into the workspace.
        textOf(found).Should().Be(
            $"{handbook.Replace('\\', '/')}/conventions.md:3: Conventions > Tests\nA test method is named Method_Should_Behavior_When_Condition.");
        textOf(missed).Should().Be("No documentation found.");
    }

    [Fact]
    public async Task UnreadableMemory_IsReported_KeptAsItIs_AndDoesNotStopARun()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(memoryFile)!);
        await File.WriteAllTextAsync(memoryFile, "{ not json", TestContext.Current.CancellationToken);
        var knowledge = createKnowledge(new KnowledgeOptions(memoryFile: memoryFile, timeProvider: time));
        var executor = createExecutor(knowledge);

        var context = await knowledge.ContextBuilder.BuildAsync(new AgentTask("task"), TestContext.Current.CancellationToken);
        var recalled = await executor.ExecuteAsync(call("recall", "{}"), TestContext.Current.CancellationToken);
        var remembered = await executor.ExecuteAsync(
            call("remember", """{ "title": "Test command", "content": "Run the tests." }"""),
            TestContext.Current.CancellationToken);
        var record = () => knowledge.RunJournal!.RecordAsync(
            new AgentTask("task"),
            new AgentResult(AgentStatus.Succeeded, "Done."),
            TestContext.Current.CancellationToken);

        // The run starts with the knowledge that could be collected.
        context.Should().Contain("## Architecture").And.NotContain("## Memory");
        logger.Events.Select(agentEvent => agentEvent.Kind).Should().Equal(AgentEventKind.KnowledgeFailed, AgentEventKind.KnowledgeContextProvided);
        logger.Events[0].Message.Should().StartWith($"A source of workspace knowledge failed: The memory file '{memoryFile}' cannot be understood:");

        // Nothing overwrites a memory that cannot be understood; the user decides what happens to it.
        recalled.Status.Should().Be(ToolStatus.Failed);
        recalled.Content.Should().StartWith($"Tool 'recall' failed: The memory file '{memoryFile}' cannot be understood:");
        remembered.Status.Should().Be(ToolStatus.Failed);
        await record.Should().ThrowAsync<InvalidDataException>();
        (await File.ReadAllTextAsync(memoryFile, TestContext.Current.CancellationToken)).Should().Be("{ not json");
    }

    [Fact]
    public async Task LimitsOfTheIndex_AreReportedToTheAgent()
    {
        var executor = createExecutor(createKnowledge(new KnowledgeOptions(maxIndexedFiles: 2)));

        var actual = await executor.ExecuteAsync(call("find_symbols", """{ "kind": "class" }"""), TestContext.Current.CancellationToken);

        textOf(actual).Should().Be(
            """
            src/Shop.App/Program.cs:6: class Shop.App.Program
                public static class Program
            src/Shop.Core/Billing/InvoiceCalculator.cs:8: class Shop.Billing.InvoiceCalculator
                public static class InvoiceCalculator
                // Calculates what a customer has to pay for an order.
            (The index does not cover 3 C# files because of its limits.)
            """.ReplaceLineEndings("\n"));
    }

    private static ToolCall call(string name, string argumentsJson) => new("call-1", name, JsonElement.Parse(argumentsJson));

    private static string textOf(ToolResult result)
    {
        result.Status.Should().Be(ToolStatus.Succeeded, result.Content);

        return result.Content.ReplaceLineEndings("\n");
    }

    private WorkspaceKnowledge createKnowledge(KnowledgeOptions? options = null) =>
        WorkspaceKnowledgeFactory.Create(workspace, options ?? new KnowledgeOptions(), logger);

    // The knowledge joins the built-in tools in one registry, so its names and schemas are checked together with theirs.
    private ToolExecutor createExecutor(WorkspaceKnowledge knowledge) =>
        new(
            AgentToolRegistryFactory.Create(
                workspace,
                new StubCommandRunner(),
                new CommandAllowListPolicy(["git"]),
                new StubApprovalService(approved: true),
                knowledge: knowledge),
            new JsonSchemaValidator());
}
