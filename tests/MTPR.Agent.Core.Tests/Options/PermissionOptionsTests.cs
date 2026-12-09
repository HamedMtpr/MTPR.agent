using MTPR.Agent.Core.Models.Security;
using MTPR.Agent.Core.Options;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Options;

public sealed class PermissionOptionsTests : UnitTest
{
    [Fact]
    public void Constructor_Should_UseTheDefaultModeWithoutRules_When_NothingIsGiven()
    {
        var actual = new PermissionOptions();

        actual.Mode.Should().Be(PermissionMode.Default);
        actual.Rules.Should().BeEmpty();
    }

    [Fact]
    public void Constructor_Should_KeepTheModeAndTheRulesInTheirOrder()
    {
        var first = PermissionRule.ForAccess(ToolAccess.Read, PermissionDecision.Deny, "**/.env");
        var second = PermissionRule.ForTool("git", PermissionDecision.Allow);

        var actual = new PermissionOptions(PermissionMode.ReadOnly, [first, second]);

        actual.Mode.Should().Be(PermissionMode.ReadOnly);
        actual.Rules.Should().Equal(first, second);
    }

    [Fact]
    public void Constructor_Should_Throw_When_TheModeIsNotKnown_OrARuleIsMissing()
    {
        var unknownMode = () => new PermissionOptions((PermissionMode)42);
        var missingRule = () => new PermissionOptions(rules: [PermissionRule.ForTool("git", PermissionDecision.Allow), null!]);

        unknownMode.Should().Throw<ArgumentOutOfRangeException>();
        missingRule.Should().Throw<ArgumentException>().WithMessage("A rule is missing.*");
    }
}
