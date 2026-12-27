using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Factories;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Models.Agents;
using MTPR.Agent.Core.Models.Security;
using MTPR.Agent.Core.Options;
using MTPR.Agent.Core.Policies;
using MTPR.Agent.Core.Tests.TestDoubles;
using MTPR.Agent.Core.Tests.Tools;

namespace MTPR.Agent.Core.Tests.Factories;

/// <summary>
/// Answers the messages of a conversation with runners as the host assembles them, one for each message.
/// </summary>
public sealed class ConversationRunnerFactoryTests : WorkspaceTestBase
{
    private const string writeNotes = "```tool_call\n{\"name\":\"write_file\",\"arguments\":{\"path\":\"notes.md\",\"content\":\"# Notes\"}}\n```";

    private readonly AgentConversation conversation = new() { Service = "test" };
    private readonly SpyAgentLogger logger = new();

    [Fact]
    public async Task AQuestion_Should_CompleteWithItsAnswer_AndTheNextMessageGoesOnWithIt()
    {
        var first = new StubLanguageModel(answer("The workspace is empty."));
        var second = new StubLanguageModel(answer("Because nobody wrote a file."));

        var actual = await send("What is in the workspace?", first);
        await send("Why?", second);

        actual.Status.Should().Be(AgentStatus.Succeeded);
        actual.Summary.Should().Be("The workspace is empty.");

        var messages = second.Conversations[0];
        messages.Skip(1).Select(message => message.Content).Should().Equal("What is in the workspace?", "The workspace is empty.", "Why?");
        messages[0].Should().Be(first.Conversations[0][0]);
        messages[0].Content.Should().Contain("Coding workflow.").And.Contain("Conversation. The user sends one message after the other");
        conversation.Turns.Should().HaveCount(2);
    }

    [Fact]
    public async Task AMessageThatChangesAFile_Should_NeedTheVerificationOfItsChange()
    {
        var actual = await send("Write the notes.", new StubLanguageModel(answer(writeNotes), answer("I wrote them.")), maxIterations: 2);

        actual.Status.Should().Be(AgentStatus.IterationLimitReached);
        conversation.Turns.Single().ChangedPaths.Should().Equal("notes.md");
        logger.Events.Should().Contain(item => item.Kind == AgentEventKind.Warning && item.Message.Contains("The build must pass after the last change"));
    }

    [Fact]
    public async Task AMessageOfAnAgentThatOnlyReads_Should_GetItsWorkflowAndTheRulesOfTheConversation()
    {
        var model = new StubLanguageModel(answer("The workspace is empty."));

        var actual = await send("What is in the workspace?", model, new ProductionOptions(new PermissionOptions(PermissionMode.ReadOnly)));

        actual.Status.Should().Be(AgentStatus.Succeeded);
        model.Conversations[0][0].Content.Should().Contain("Read-only workflow.").And.Contain("Conversation. The user sends").And.NotContain("Coding workflow.");
    }

    [Fact]
    public async Task AMessage_Should_EndAsFailed_When_ACommandThatRanAfterItsAnswerCannotBeRecorded()
    {
        // After the answer, Git tells what the message left in the workspace. The conversation goes on without that when Git fails.
        var log = new ThrowingAuditLog(entry => entry.Kind == "command.executed");

        var actual = await send("What is in the workspace?", new StubLanguageModel(answer("The workspace is empty.")), new ProductionOptions(auditLog: log));

        actual.Status.Should().Be(AgentStatus.Failed);
        actual.Summary.Should().Be("The run stopped because of an unexpected error: The audit log cannot be written.");
        log.Only("run.completed").Data["status"]!.GetValue<string>().Should().Be("Failed");

        // The message has its answer, and the next message can refer to it.
        conversation.Turns.Should().ContainSingle().Which.Answer.Should().Be("The workspace is empty.");
    }

    [Fact]
    public async Task AConversationWithoutALimit_Should_HaveTheDefaultOne()
    {
        await send(new('r', 80_000), new StubLanguageModel(answer("It is long.")));
        await send("Go on.", new StubLanguageModel(answer("Done.")));

        logger.Events.Should().ContainSingle(item => item.Kind == AgentEventKind.ConversationDigested)
            .Which.Message.Should().Contain("three quarters of the 100000 characters");
    }

    private static LanguageModelResponse answer(string content) => new(content, FinishReason.Stop, new TokenUsage(100, 20));

    private Task<AgentResult> send(string message, ILanguageModel model, ProductionOptions? production = null, int maxIterations = 5) =>
        AgentRunnerFactory.CreateForCoding(
            model,
            Root,
            new StubCommandRunner(),
            new CommandAllowListPolicy(["git"]),
            new StubApprovalService(approved: true),
            logger,
            new AgentOptions("test-model", maxIterations),
            production: production,
            conversation: conversation).RunAsync(new AgentTask(message), TestContext.Current.CancellationToken);
}
