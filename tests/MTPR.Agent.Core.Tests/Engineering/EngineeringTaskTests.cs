using MTPR.Agent.Core.Abstractions.Agents;
using MTPR.Agent.Core.Models.Engineering;
using MTPR.Agent.Core.Validators;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Engineering;

public sealed class EngineeringTaskTests : UnitTest
{
    [Fact]
    public void Constructor_Should_CreateAGeneralTaskForTheWholeWorkspace_WithANewIdentifier()
    {
        var actual = new EngineeringTask("Add paging");
        var other = new EngineeringTask("Add paging");

        ((IAgentTask)actual).Description.Should().Be("Add paging");
        actual.Kind.Should().Be(EngineeringTaskKind.General);
        actual.Target.Should().BeEmpty();
        TaskIdValidator.IsValid(actual.Id).Should().BeTrue();
        other.Id.Should().NotBe(actual.Id);
    }

    [Fact]
    public void Constructor_Should_KeepGivenValues()
    {
        var actual = new EngineeringTask("Fix rounding", EngineeringTaskKind.BugFix, " tests/Shop.Tests.csproj ", "fix-rounding");

        actual.Description.Should().Be("Fix rounding");
        actual.Kind.Should().Be(EngineeringTaskKind.BugFix);
        actual.Target.Should().Be("tests/Shop.Tests.csproj");
        actual.Id.Should().Be("fix-rounding");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void Constructor_Should_Throw_When_DescriptionIsMissing(string? description)
    {
        var act = () => new EngineeringTask(description!);

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Constructor_Should_Throw_When_TargetIsNull()
    {
        var act = () => new EngineeringTask("task", target: null!);

        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Constructor_Should_Throw_When_KindIsUnknown()
    {
        var act = () => new EngineeringTask("task", (EngineeringTaskKind)99);

        act.Should().Throw<ArgumentOutOfRangeException>().WithParameterName("kind");
    }

    [Theory]
    [InlineData("")]
    [InlineData("../other")]
    [InlineData("with space")]
    public void Constructor_Should_Throw_When_IdentifierIsInvalid(string id)
    {
        var act = () => new EngineeringTask("task", id: id);

        act.Should().Throw<ArgumentException>().WithParameterName(nameof(id)).WithMessage("A task identifier consists of*");
    }
}
