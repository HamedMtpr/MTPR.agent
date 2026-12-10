using Mtpr.TestUtilities;

namespace MTPR.Agent.ProviderSimulator.Tests;

public sealed class SimulatorOptionsTests : UnitTest
{
    [Fact]
    public void Options_Should_HaveDefaults()
    {
        SimulatorOptions actual = new();

        actual.Port.Should().Be(8113);
        actual.DatabasePath.Should().Be(SimulatorOptions.DefaultDatabasePath);
        actual.RunName.Should().BeNull();
        actual.Replay.Should().BeNull();
        actual.Strict.Should().BeFalse();
        actual.AnswerWait.Should().Be(TimeSpan.FromMinutes(10));
        actual.ContextTokens.Should().BeNull();
        actual.StreamChunkCharacters.Should().Be(40);
        actual.StreamDelay.Should().Be(TimeSpan.Zero);
        actual.TimeProvider.Should().BeSameAs(TimeProvider.System);
        actual.Output.Should().BeSameAs(TextWriter.Null);
        actual.Invoking(options => options.Validate()).Should().NotThrow();
    }

    [Fact]
    public void DefaultDatabasePath_Should_LieInTheApplicationDataOfTheUser()
    {
        var actual = SimulatorOptions.DefaultDatabasePath;

        Path.IsPathRooted(actual).Should().BeTrue();
        actual.Should().StartWith(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.DoNotVerify));
        actual.Should().EndWith(Path.Combine("MTPR.Agent", "ProviderSimulator", "simulator.db"));
    }

    [Fact]
    public void Validate_Should_AcceptTheSmallestValues()
    {
        SimulatorOptions actual = new() { Port = 0, AnswerWait = TimeSpan.FromTicks(1), ContextTokens = 1, StreamChunkCharacters = 1 };

        actual.Invoking(options => options.Validate()).Should().NotThrow();
        (actual with { Port = 65535, AnswerWait = SimulatorOptions.LongestAnswerWait }).Invoking(options => options.Validate()).Should().NotThrow();
    }

    [Fact]
    public void Validate_Should_SayWhichSettingCannotBeUsed()
    {
        (SimulatorOptions Options, string Expected)[] cases =
        [
            (new() { Port = -1 }, "The port is a number from 0 to 65535."),
            (new() { Port = 65536 }, "The port is a number from 0 to 65535."),
            (new() { DatabasePath = " " }, "The path of the database is missing."),
            (new() { AnswerWait = TimeSpan.Zero }, "The wait for an answer is longer than zero and at most a day."),
            (new() { AnswerWait = TimeSpan.FromDays(1) + TimeSpan.FromTicks(1) }, "The wait for an answer is longer than zero and at most a day."),
            (new() { ContextTokens = 0 }, "The context of the model has at least one token."),
            (new() { StreamChunkCharacters = 0 }, "A chunk of a stream has at least one character."),
            (new() { StreamDelay = TimeSpan.FromMilliseconds(-1) }, "The pause between two chunks cannot be negative."),
        ];

        foreach (var (options, expected) in cases)
        {
            options.Invoking(invalid => invalid.Validate()).Should().Throw<SimulatorException>().WithMessage(expected)
                .Which.Problem.Should().Be(SimulatorProblem.Invalid);
        }
    }
}
