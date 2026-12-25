using MTPR.Agent.Presentation.Chat;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Presentation.Tests.Chat;

public sealed class LimitViewModelTests : UnitTest
{
    private readonly LimitViewModel calls = new("maxModelCalls", "Model calls", string.Empty);
    private readonly LimitViewModel cost = new("maxCost", "Cost", "USD", isWhole: false);
    private readonly LimitViewModel time = new("maxDurationSeconds", "Time", "minutes", 60, isWhole: false);

    [Fact]
    public void Limit_Should_ShowTheOneOfTheSession_AndWhatHoldsWithoutIt()
    {
        List<string?> raised = [];

        time.PropertyChanged += (_, changed) => raised.Add(changed.PropertyName);
        time.Show(own: 1800, inherited: 100);

        (time.Name, time.Title, time.Unit, time.Text, time.Hint).Should().Be(("maxDurationSeconds", "Time", "minutes", "30", "1.67"));
        time.IsEdited.Should().BeFalse();
        raised.Should().BeEquivalentTo([nameof(LimitViewModel.Hint), nameof(LimitViewModel.Text)]);

        time.Show(own: null, inherited: null);

        (time.Text, time.Hint).Should().Be(("", "No limit"));
        time.IsEdited.Should().BeFalse();
    }

    [Fact]
    public void Limit_Should_KeepWhatTheUserIsWriting()
    {
        calls.Show(own: 20, inherited: null);
        calls.Text = "25";

        calls.IsEdited.Should().BeTrue();

        // Another client changed the limit meanwhile.
        calls.Show(own: 30, inherited: null);

        calls.Text.Should().Be("25");
        calls.IsEdited.Should().BeTrue();

        // The text was sent, and the service took it.
        calls.Settle("25");
        calls.IsEdited.Should().BeFalse();
        calls.Show(own: 25, inherited: null);
        calls.Text.Should().Be("25");
    }

    [Theory]
    [InlineData("20", 20)]
    [InlineData(" 20.0 ", 20)]
    [InlineData("\u06F2\u06F0", 20)]
    public void Read_Should_TakeAWholeNumber(string text, int expected)
    {
        calls.Text = text;

        calls.Read(out var limit).Should().BeNull();
        limit.Should().Be(expected);
    }

    [Fact]
    public void Read_Should_TakeAPartOfAUnit_AndWriteItAsTheSettingsDo()
    {
        time.Text = "1.5";
        cost.Text = "0.25";

        time.Read(out var seconds).Should().BeNull();
        cost.Read(out var price).Should().BeNull();

        seconds.Should().Be(90);
        price.Should().Be(0.25m);
    }

    [Fact]
    public void Read_Should_TakeAnEmptyTextForNoLimit()
    {
        calls.Text = " ";

        calls.Read(out var limit).Should().BeNull();
        limit.Should().BeNull();
    }

    [Theory]
    [InlineData("a few", "Model calls: 'a few' is no number. A number has a decimal point and no other separators, such as 1500 or 0.5.")]
    [InlineData("1,500", "Model calls: '1,500' is no number. A number has a decimal point and no other separators, such as 1500 or 0.5.")]
    [InlineData("-1", "Model calls: '-1' is no number. A number has a decimal point and no other separators, such as 1500 or 0.5.")]
    [InlineData("0", "Model calls: a limit must be greater than zero. An empty field leaves it to the settings.")]
    [InlineData("1.5 ", "Model calls: '1.5' is no whole number.")]
    public void Read_Should_SayWhatIsWrong(string text, string expected)
    {
        calls.Text = text;

        calls.Read(out var limit).Should().Be(expected);
        limit.Should().BeNull();
    }

    [Fact]
    public void Describe_Should_WriteTheLimitWithItsUnit()
    {
        time.Describe(1800).Should().Be("30 minutes");
        time.Describe(60).Should().Be("1 minute");
        cost.Describe(0.5m).Should().Be("0.5 USD");
        calls.Describe(20).Should().Be("20 model calls");
        calls.Describe(1).Should().Be("1 model call");
    }
}
