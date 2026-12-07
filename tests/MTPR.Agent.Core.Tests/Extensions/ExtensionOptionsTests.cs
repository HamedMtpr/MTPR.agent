using MTPR.Agent.Core.Models.Extensions;
using MTPR.Agent.Core.Options;
using MTPR.Agent.Core.Tests.TestDoubles;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Extensions;

public sealed class ExtensionOptionsTests : UnitTest
{
    [Fact]
    public void Constructor_Should_UseDefaults()
    {
        var actual = new ExtensionOptions([]);

        actual.Directories.Should().BeEmpty();
        actual.Configurations.Should().BeEmpty();
        actual.HookTimeout.Should().Be(ExtensionOptions.DefaultHookTimeout);
        actual.ToolTimeout.Should().Be(ExtensionOptions.DefaultToolTimeout);
        actual.MaxContextCharactersPerExtension.Should().Be(ExtensionOptions.DefaultMaxContextCharactersPerExtension);
        actual.MaxContextCharacters.Should().Be(ExtensionOptions.DefaultMaxContextCharacters);
        actual.TimeProvider.Should().BeSameAs(TimeProvider.System);
    }

    [Fact]
    public void Constructor_Should_KeepGivenValues()
    {
        var configurations = new Dictionary<string, ExtensionConfiguration> { ["sample"] = new(false, JsonTestData.Parse("{}")) };
        var time = new ManualTimeProvider();

        var actual = new ExtensionOptions(
            ["extensions"],
            configurations,
            TimeSpan.FromSeconds(2),
            TimeSpan.FromSeconds(3),
            maxContextCharactersPerExtension: 4,
            maxContextCharacters: 5,
            timeProvider: time);

        actual.Directories.Should().Equal(Path.GetFullPath("extensions"));
        actual.Configurations.Should().BeSameAs(configurations);
        actual.HookTimeout.Should().Be(TimeSpan.FromSeconds(2));
        actual.ToolTimeout.Should().Be(TimeSpan.FromSeconds(3));
        actual.MaxContextCharactersPerExtension.Should().Be(4);
        actual.MaxContextCharacters.Should().Be(5);
        actual.TimeProvider.Should().BeSameAs(time);
    }

    [Fact]
    public void GetConfiguration_Should_ReturnWhatTheUserConfigured()
    {
        var configuration = new ExtensionConfiguration(false, JsonTestData.Parse("""{ "greeting": "Hello" }"""));
        var options = new ExtensionOptions([], new Dictionary<string, ExtensionConfiguration> { ["sample"] = configuration });

        options.GetConfiguration("sample").Should().BeSameAs(configuration);
    }

    [Fact]
    public void GetConfiguration_Should_EnableExtensionWithoutSettings_When_UserConfiguredNothing()
    {
        var actual = new ExtensionOptions([]).GetConfiguration("sample");

        actual.Should().BeSameAs(ExtensionConfiguration.Default);
        actual.Enabled.Should().BeTrue();
        actual.Settings.EnumerateObject().Should().BeEmpty();
    }

    [Fact]
    public void GetConfiguration_Should_Throw_When_IdIsNull()
    {
        var act = () => new ExtensionOptions([]).GetConfiguration(null!);

        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Constructor_Should_Throw_When_DirectoriesAreNull()
    {
        var act = () => new ExtensionOptions(null!);

        act.Should().Throw<ArgumentNullException>();
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public void Constructor_Should_Throw_When_DirectoryIsBlank(string directory)
    {
        var act = () => new ExtensionOptions([directory]);

        act.Should().Throw<ArgumentException>();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(4_294_967_295d)]
    public void Constructor_Should_Throw_When_HookTimeoutIsOutOfRange(double milliseconds)
    {
        var act = () => new ExtensionOptions([], hookTimeout: TimeSpan.FromMilliseconds(milliseconds));

        act.Should().Throw<ArgumentOutOfRangeException>().WithParameterName("hookTimeout");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(4_294_967_295d)]
    public void Constructor_Should_Throw_When_ToolTimeoutIsOutOfRange(double milliseconds)
    {
        var act = () => new ExtensionOptions([], toolTimeout: TimeSpan.FromMilliseconds(milliseconds));

        act.Should().Throw<ArgumentOutOfRangeException>().WithParameterName("toolTimeout");
    }

    [Fact]
    public void Constructor_Should_AcceptLargestTimeout()
    {
        var largest = TimeSpan.FromMilliseconds(4_294_967_294d);

        var actual = new ExtensionOptions([], hookTimeout: largest, toolTimeout: largest);

        actual.HookTimeout.Should().Be(largest);
        actual.ToolTimeout.Should().Be(largest);
    }

    [Fact]
    public void Constructor_Should_Throw_When_ContextLimitIsNotPositive()
    {
        var perExtension = () => new ExtensionOptions([], maxContextCharactersPerExtension: 0);
        var total = () => new ExtensionOptions([], maxContextCharacters: 0);

        perExtension.Should().Throw<ArgumentOutOfRangeException>();
        total.Should().Throw<ArgumentOutOfRangeException>();
    }
}
