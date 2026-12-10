using MTPR.Agent.ProviderSimulator.CommandLine;
using Mtpr.TestUtilities;

namespace MTPR.Agent.ProviderSimulator.Tests.CommandLine;

public sealed class CommandArgumentsTests : UnitTest
{
    private static readonly string[] valueOptions = ["--text", "--delay"];
    private static readonly string[] flagOptions = ["--full"];

    [Fact]
    public void Parse_Should_TellOptionsFromWhatStandsByItself()
    {
        var actual = CommandArguments.Parse(["12", "--text", "--not an option--", "--full", "second", "--delay", "250"], valueOptions, flagOptions);

        actual.Required(0, "a number").Should().Be("12");
        actual.Optional(1).Should().Be("second");
        actual.Optional(2).Should().BeNull();
        actual.Value("--text").Should().Be("--not an option--");
        actual.Number("--delay").Should().Be(250);
        actual.Has("--full").Should().BeTrue();
    }

    [Fact]
    public void Parse_Should_ReadACommandWithoutArguments()
    {
        var actual = CommandArguments.Parse([], valueOptions, flagOptions);

        actual.Optional(0).Should().BeNull();
        actual.Value("--text").Should().BeNull();
        actual.Number("--delay").Should().BeNull();
        actual.Has("--full").Should().BeFalse();
    }

    [Fact]
    public void Parse_Should_KeepTheLastValueOfAnOptionThatIsGivenTwice()
    {
        var actual = CommandArguments.Parse(["--text", "first", "--text", "second"], valueOptions, flagOptions);

        actual.Value("--text").Should().Be("second");
    }

    [Theory]
    [InlineData("--unknown", "The option '--unknown' is not known for this command.")]
    [InlineData("--Text", "The option '--Text' is not known for this command.")]
    [InlineData("--text", "The option '--text' needs a value.")]
    public void Parse_Should_RejectAnOptionThatItCannotRead(string last, string expected)
    {
        var actual = () => CommandArguments.Parse(["12", last], valueOptions, flagOptions);

        actual.Should().Throw<UsageException>().WithMessage(expected);
    }

    [Theory]
    [InlineData("soon")]
    [InlineData("1.5")]
    [InlineData("")]
    public void Number_Should_RejectAValueThatIsNoWholeNumber(string value)
    {
        var arguments = CommandArguments.Parse(["--delay", value], valueOptions, flagOptions);

        var actual = () => arguments.Number("--delay");

        actual.Should().Throw<UsageException>().WithMessage($"The value '{value}' of the option '--delay' is not a whole number.");
    }

    [Fact]
    public void Number_Should_ReadANegativeNumber()
    {
        CommandArguments.Parse(["--delay", "-5"], valueOptions, flagOptions).Number("--delay").Should().Be(-5);
    }

    [Fact]
    public void Required_Should_SayWhatIsMissing()
    {
        var actual = () => CommandArguments.Parse(["--full"], valueOptions, flagOptions).Required(0, "the number of a request");

        actual.Should().Throw<UsageException>().WithMessage("The command needs the number of a request.");
    }
}
