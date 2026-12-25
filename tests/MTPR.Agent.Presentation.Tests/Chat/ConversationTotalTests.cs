using MTPR.Agent.Presentation.Chat;
using MTPR.Agent.Presentation.Tests.TestDoubles;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Presentation.Tests.Chat;

public sealed class ConversationTotalTests : UnitTest
{
    [Fact]
    public void Total_Should_AddUpWhatTheMessagesCost()
    {
        ConversationTotal total = new();

        total.ToString().Should().BeEmpty();

        total.Start();

        // The first message has no answer yet, so nothing is said about its cost.
        total.ToString().Should().Be("1 message");

        total.Add(Events.UsageOf(0.0100m));
        total.ToString().Should().Be("1 message, 0.01 USD");

        total.Start();
        total.Add(Events.UsageOf(0.0023m));
        total.ToString().Should().Be("2 messages, 0.0123 USD");

        total.Start();
        total.Add(Events.UsageOf(0.5m, "EUR"));
        total.ToString().Should().Be("3 messages, 0.5 EUR + 0.0123 USD");
    }

    [Fact]
    public void Total_Should_SayThatItIsNotAllThatTheMessagesCost()
    {
        ConversationTotal total = new();

        total.Start();
        total.Add(null);
        total.ToString().Should().Be("1 message, unknown cost");

        total.Start();
        total.Add(Events.UsageOf(cost: null));
        total.Start();
        total.Add(Events.UsageOf(0.5m));
        total.ToString().Should().Be("3 messages, 0.5 USD + unknown cost");
    }
}
