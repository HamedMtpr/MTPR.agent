using System.Text.Json;
using MTPR.Agent.Core.Factories;
using MTPR.Agent.Core.Loggers;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Models.Agents;
using MTPR.Agent.Core.Options;
using MTPR.Agent.Core.Policies;
using MTPR.Agent.Core.Runners;
using MTPR.Agent.Core.Tests.TestDoubles;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Reviewers;

public partial class IndependentReviewEndToEndTests
{
    [Fact]
    [Trait("Category", "RealDotnet")]
    public async Task RealAgentLoop_ReviewsChangeBeforeCompletion()
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        timeout.CancelAfter(TestTimeLimits.RealDotnet);
        var token = timeout.Token;
        var commands = new ProcessCommandRunner();
        await createCoveredBaselineAsync(commands, token);

        const string task = "Add Calculator.Subtract and cover it with a test.";
        const string calculator = "public static class Calculator { public static int Add(int a, int b) => a + b; public static int Subtract(int a, int b) => a - b; }";
        const string calculatorTests = "public class CalculatorTests { [Xunit.Fact] public void Adds() => Xunit.Assert.Equal(5, Calculator.Add(2, 3)); [Xunit.Fact] public void Subtracts() => Xunit.Assert.Equal(1, Calculator.Subtract(3, 2)); }";

        // The scripted author follows the coding workflow but tries to complete the task before it reviews the change.
        // The review invokes the independent reviewer on the same model, so the seventh response is the reviewer's answer.
        var model = new StubLanguageModel(
            respond(toolCall("write_file", JsonSerializer.Serialize(new { path = "src/Calculator.cs", content = calculator }))),
            respond(toolCall("write_file", JsonSerializer.Serialize(new { path = "tests/CalculatorTests.cs", content = calculatorTests }))),
            respond(toolCall("build_project", testTarget)),
            respond(toolCall("run_tests", testTarget)),
            respond(toolCall("complete_task", "{}")),
            respond(toolCall("review_code", "{}")),
            respond("""{"complete":true,"issues":[]}"""),
            respond(toolCall("complete_task", "{}")),
            respond("Subtract was added and verified."));

        // The runner comes from the production composition root: real tools, analyzers, completion criteria and MSBuild evaluation.
        var runner = AgentRunnerFactory.CreateForCoding(
            model,
            Root,
            commands,
            new CommandAllowListPolicy(["git", "dotnet"]),
            new StubApprovalService(approved: true),
            new NullAgentLogger(),
            new AgentOptions("model"));

        var actual = await runner.RunAsync(new AgentTask(task), token);

        actual.Status.Should().Be(AgentStatus.Succeeded, actual.Summary);
        actual.Summary.Should().Be("Subtract was added and verified.");
        model.RequestCount.Should().Be(9);
        model.Conversations[0][0].Content.Should().Contain("Coding workflow").And.Contain("review_code");

        // Completion is rejected inside the loop while the change is not reviewed.
        model.Conversations[5][^1].Content.Should().Contain("must be reviewed before completion");

        // The reviewer starts from a fresh context: its instructions, the task, the change and the evidence, without the author's conversation.
        var review = model.Conversations[6];
        review.Should().HaveCount(2);
        review[0].Role.Should().Be(ChatRole.System);
        review[0].Content.Should().StartWith("Independently review");
        review[1].Content.Should().Contain(task).And.Contain("Calculator.cs").And.Contain("Current-run coverage")
            .And.NotContain("tool_call").And.NotContain("Coding workflow");

        // The complete review of the tested change opens the gate.
        model.Conversations[7][^1].Content.Should().Contain("Code Review Report").And.NotContain("Review incomplete");
        model.Conversations[8][^1].Content.Should().Contain("All completion criteria are met");
        (await File.ReadAllTextAsync(PathOf("src/Calculator.cs"), token)).Should().Be(calculator);
    }

    private static LanguageModelResponse respond(string content) =>
        new(content, FinishReason.Stop, new TokenUsage(1, 1));

    private static string toolCall(string name, string argumentsJson) =>
        $"```tool_call\n{{\"name\":\"{name}\",\"arguments\":{argumentsJson}}}\n```";
}
