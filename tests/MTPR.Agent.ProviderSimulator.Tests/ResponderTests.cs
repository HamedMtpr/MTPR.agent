using MTPR.Agent.Core.Exceptions;
using MTPR.Agent.Core.Models;
using MTPR.Agent.ProviderSimulator.Models;

namespace MTPR.Agent.ProviderSimulator.Tests;

/// <summary>
/// A request waits in the store until a responder answers it through the control interface, and the answer reaches the caller.
/// </summary>
public sealed class ResponderTests : SimulatorTest
{
    private static readonly LanguageModelRequest first = RequestOf("gpt-4o", (ChatRole.System, "You are an agent."), (ChatRole.User, "List the files."));

    [Fact]
    public async Task Next_Should_ReturnNothing_When_NoRequestArrives()
    {
        var simulator = await StartAsync();
        var client = ClientOf(simulator);

        (await client.NextAsync(TimeSpan.Zero, Token)).Should().BeNull();
        (await client.NextAsync(TimeSpan.FromMilliseconds(150), Token)).Should().BeNull();
        (await client.WaitingAsync(Token)).Should().BeEmpty();
    }

    [Fact]
    public async Task Next_Should_WaitForARequestToArrive()
    {
        var simulator = await StartAsync();
        var client = ClientOf(simulator);
        var model = ModelOf(simulator, ProviderProfile.OpenAi);

        // The responder asks first, and the request arrives while it waits.
        var next = client.NextAsync(TimeSpan.FromSeconds(60), Token);

        await Task.Delay(100, Token);
        next.IsCompleted.Should().BeFalse();

        var call = model.CompleteAsync(first, Token);
        var waiting = await next;

        waiting.Should().NotBeNull();
        waiting.State.Should().Be(ExchangeStates.Waiting);
        await client.AnswerAsync(waiting.Id, SimulatedAnswer.Of("Here they are."), Token);
        (await call).Content.Should().Be("Here they are.");
    }

    [Fact]
    public async Task Next_Should_End_When_TheResponderGoesAwayOrTheSimulatorStops()
    {
        var simulator = await StartAsync();
        var client = ClientOf(simulator);

        // A responder that gives up its wait does not disturb the simulator.
        using var patience = CancellationTokenSource.CreateLinkedTokenSource(Token);

        var abandoned = () => client.NextAsync(TimeSpan.FromSeconds(600), patience.Token);
        var cancelled = abandoned.Should().ThrowAsync<OperationCanceledException>();

        await Task.Delay(100, Token);
        await patience.CancelAsync();
        await cancelled;
        (await client.StatusAsync(Token)).Waiting.Should().Be(0);

        // A responder that still waits when the simulator stops is told so at once.
        var waiting = () => client.NextAsync(TimeSpan.FromSeconds(600), Token);
        var stopped = waiting.Should().ThrowAsync<SimulatorException>();

        await Task.Delay(100, Token);
        await simulator.DisposeAsync();

        (await stopped).Which.Problem.Should().Be(SimulatorProblem.Unreachable);
    }

    [Fact]
    public async Task Waiting_Should_ListTheRequestsThatWait_TheOldestFirst()
    {
        var simulator = await StartAsync();
        var client = ClientOf(simulator);
        var openAi = ModelOf(simulator, ProviderProfile.OpenAi).CompleteAsync(first with { Model = "first-model" }, Token);
        var earlier = await waitForAsync(client, 1);
        var anthropic = ModelOf(simulator, ProviderProfile.Anthropic).CompleteAsync(
            RequestOf("second-model", (ChatRole.System, "You are a reviewer."), (ChatRole.User, "Review the change.")),
            Token);
        var waiting = await waitForAsync(client, 2);

        waiting.Select(exchange => exchange.Model).Should().Equal("first-model", "second-model");
        waiting.Select(exchange => exchange.Provider).Should().Equal("openai", "anthropic");
        waiting.Select(exchange => exchange.Sequence).Should().Equal(1, 2);
        waiting[0].Id.Should().Be(earlier[0].Id);

        // A list carries what every request adds, and not the whole conversation.
        waiting.Should().AllSatisfy(exchange =>
        {
            exchange.Messages.Should().BeNull();
            exchange.Added.Should().HaveCount(2);
        });
        (await client.StatusAsync(Token)).Waiting.Should().Be(2);
        (await client.RunsAsync(Token)).Should().ContainSingle().Which.Should().BeEquivalentTo(new { Exchanges = 2, Waiting = 2, Current = true });

        // The later request is answered first, and the earlier one still waits.
        await client.AnswerAsync(waiting[1].Id, SimulatedAnswer.Of("second"), Token);
        (await anthropic).Content.Should().Be("second");
        (await client.NextAsync(TimeSpan.Zero, Token))!.Id.Should().Be(waiting[0].Id);
        await client.AnswerAsync(waiting[0].Id, SimulatedAnswer.Of("first"), Token);
        (await openAi).Content.Should().Be("first");
        (await client.WaitingAsync(Token)).Should().BeEmpty();
    }

    [Theory]
    [MemberData(nameof(Providers))]
    public async Task Request_Should_ShowWhatItAddsToTheConversationBefore(string provider)
    {
        var simulator = await StartAsync();
        var client = ClientOf(simulator);
        var model = ModelOf(simulator, ProfileOf(provider));
        var second = first with
        {
            Messages = [.. first.Messages, new(ChatRole.Assistant, "list_directory"), new(ChatRole.User, "a.txt\nb.txt")],
        };

        var firstCall = model.CompleteAsync(first, Token);
        var firstSeen = await AnswerNextAsync(client, SimulatedAnswer.Of("list_directory"));

        await firstCall;

        var secondCall = model.CompleteAsync(second, Token);
        var secondSeen = await AnswerNextAsync(client, SimulatedAnswer.Of("Two files."));

        await secondCall;

        // The same request again, as after a failure of the call: it adds nothing.
        var againCall = model.CompleteAsync(second, Token);
        var againSeen = await AnswerNextAsync(client, SimulatedAnswer.Of("Two files."));

        await againCall;

        firstSeen.Extends.Should().BeNull();
        firstSeen.Added.Should().Equal(SystemMessage("You are an agent."), UserMessage("List the files."));
        secondSeen.Sequence.Should().Be(2);
        secondSeen.Extends.Should().Be(1);
        secondSeen.Added.Should().Equal(AssistantMessage("list_directory"), UserMessage("a.txt\nb.txt"));
        secondSeen.Messages.Should().Equal([.. firstSeen.Added, .. secondSeen.Added]);
        secondSeen.MessageCount.Should().Be(4);
        againSeen.Extends.Should().Be(2);
        againSeen.Added.Should().BeEmpty();
        againSeen.Messages.Should().Equal(secondSeen.Messages);
        againSeen.ConversationHash.Should().Be(secondSeen.ConversationHash);
    }

    [Fact]
    public async Task Answer_Should_BeRefused_When_TheRequestDoesNotWaitForIt()
    {
        var simulator = await StartAsync();
        var client = ClientOf(simulator);
        var call = ModelOf(simulator, ProviderProfile.OpenAi).CompleteAsync(first, Token);
        var waiting = await AnswerNextAsync(client, SimulatedAnswer.Of("done"));

        await call;

        var again = () => client.AnswerAsync(waiting.Id, SimulatedAnswer.Of("too late"), Token);
        var unknown = () => client.AnswerAsync(waiting.Id + 100, SimulatedAnswer.Of("for nobody"), Token);
        var empty = () => client.AnswerAsync(waiting.Id, new SimulatedAnswer(), Token);
        var missing = () => client.ExchangeAsync(waiting.Id + 100, Token);

        (await again.Should().ThrowAsync<SimulatorException>().WithMessage($"Request {waiting.Id} does not wait for an answer."))
            .Which.Problem.Should().Be(SimulatorProblem.Conflict);
        (await unknown.Should().ThrowAsync<SimulatorException>().WithMessage($"No request has the number {waiting.Id + 100}."))
            .Which.Problem.Should().Be(SimulatorProblem.NotFound);
        (await empty.Should().ThrowAsync<SimulatorException>().WithMessage("An answer needs a text or a failure."))
            .Which.Problem.Should().Be(SimulatorProblem.Invalid);
        (await missing.Should().ThrowAsync<SimulatorException>()).Which.Problem.Should().Be(SimulatorProblem.NotFound);
        (await client.ExchangeAsync(waiting.Id, Token)).Answer.Should().Be(SimulatedAnswer.Of("done"));
    }

    [Fact]
    public async Task Responder_Should_BeAbleToFailACall()
    {
        var simulator = await StartAsync();
        var client = ClientOf(simulator);
        var call = () => ModelOf(simulator, ProviderProfile.Anthropic).CompleteAsync(first, Token);

        var failing = call.Should().ThrowAsync<LanguageModelException>();
        var waiting = await AnswerNextAsync(client, SimulatedAnswer.Failing(FailureKind.Status, 529));

        (await failing).Which.StatusCode.Should().Be(529);

        var stored = await client.ExchangeAsync(waiting.Id, Token);

        stored.State.Should().Be(ExchangeStates.Answered);
        stored.AnsweredBy.Should().Be(AnswerSources.Responder);
        stored.CompletionTokens.Should().Be(0);
    }

    [Fact]
    public async Task Call_Should_FailAsAGatewayThatTimedOut_When_NoResponderAnswersInTime()
    {
        var simulator = await StartAsync(Options with { AnswerWait = TimeSpan.FromMilliseconds(200) });
        var client = ClientOf(simulator);
        var call = () => ModelOf(simulator, ProviderProfile.OpenAi).CompleteAsync(first, Token);

        (await call.Should().ThrowAsync<LanguageModelException>()).Which.StatusCode.Should().Be(504);

        var stored = (await client.ExchangesAsync(simulator.Run, Token)).Should().ContainSingle().Subject;

        stored.State.Should().Be(ExchangeStates.Expired);
        stored.AnsweredBy.Should().Be(AnswerSources.Simulator);
        stored.Note.Should().Be("No responder answered within 0.2 second(s).");
        stored.Answer!.Failure.Should().BeEquivalentTo(new { Kind = FailureKind.Status, Status = 504, Message = "No responder answered the request in time." });
        (await client.WaitingAsync(Token)).Should().BeEmpty();

        var late = () => client.AnswerAsync(stored.Id, SimulatedAnswer.Of("too late"), Token);

        (await late.Should().ThrowAsync<SimulatorException>()).Which.Problem.Should().Be(SimulatorProblem.Conflict);
    }

    [Fact]
    public async Task Call_Should_BeGivenUp_When_TheCallerGoesAway()
    {
        var simulator = await StartAsync();
        var client = ClientOf(simulator);

        using var patience = CancellationTokenSource.CreateLinkedTokenSource(Token);

        var call = () => ModelOf(simulator, ProviderProfile.OpenAi).CompleteAsync(first, patience.Token);
        var cancelled = call.Should().ThrowAsync<OperationCanceledException>();
        var waiting = await waitForAsync(client, 1);

        await patience.CancelAsync();
        await cancelled;

        var stored = await waitForStateAsync(client, waiting[0].Id, ExchangeStates.Abandoned);

        stored.AnsweredBy.Should().Be(AnswerSources.Simulator);
        stored.Answer.Should().Be(SimulatedAnswer.Failing(FailureKind.Disconnect));
        stored.Note.Should().Be("The caller went away, or the simulator stopped, before there was an answer.");
        (await client.WaitingAsync(Token)).Should().BeEmpty();
    }

    [Fact]
    public async Task Call_Should_LoseItsConnection_When_TheSimulatorStops()
    {
        var simulator = await StartAsync();
        var client = ClientOf(simulator);
        var call = () => ModelOf(simulator, ProviderProfile.Google).CompleteAsync(first, Token);
        var failing = call.Should().ThrowAsync<LanguageModelException>();
        var waiting = await waitForAsync(client, 1);

        await simulator.DisposeAsync();

        (await failing).Which.InnerException.Should().BeOfType<HttpRequestException>();

        // The next simulator on the same database finds the request given up, and nothing waits.
        var restarted = await StartAsync(Options with { RunName = "after-the-stop" });
        var stored = await ClientOf(restarted).ExchangeAsync(waiting[0].Id, Token);

        stored.State.Should().Be(ExchangeStates.Abandoned);
        stored.Answer.Should().Be(SimulatedAnswer.Failing(FailureKind.Disconnect));
        (await ClientOf(restarted).WaitingAsync(Token)).Should().BeEmpty();
    }

    private static async Task<IReadOnlyList<Exchange>> waitForAsync(SimulatorClient client, int count)
    {
        while (true)
        {
            var waiting = await client.WaitingAsync(Token);

            if (waiting.Count >= count)
            {
                return waiting;
            }

            await Task.Delay(20, Token);
        }
    }

    private static async Task<Exchange> waitForStateAsync(SimulatorClient client, long id, string state)
    {
        while (true)
        {
            var exchange = await client.ExchangeAsync(id, Token);

            if (exchange.State == state)
            {
                return exchange;
            }

            await Task.Delay(20, Token);
        }
    }
}
