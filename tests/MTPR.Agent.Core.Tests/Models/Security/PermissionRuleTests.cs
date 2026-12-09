using MTPR.Agent.Core.Models.Security;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Models.Security;

public sealed class PermissionRuleTests : UnitTest
{
    [Fact]
    public void ForTool_Should_CreateARuleForTheCallsOfATool()
    {
        var actual = PermissionRule.ForTool("run_command", PermissionDecision.Allow, "dotnet test*");

        actual.Tool.Should().Be("run_command");
        actual.Access.Should().BeNull();
        actual.Pattern.Should().Be("dotnet test*");
        actual.Decision.Should().Be(PermissionDecision.Allow);
        actual.Describe().Should().Be("allow the tool 'run_command' on 'dotnet test*'");
    }

    [Fact]
    public void ForAccess_Should_CreateARuleForAKindOfAccess()
    {
        var actual = PermissionRule.ForAccess(ToolAccess.Read, PermissionDecision.Deny, "**/.env");

        actual.Tool.Should().BeNull();
        actual.Access.Should().Be(ToolAccess.Read);
        actual.Pattern.Should().Be("**/.env");
        actual.Decision.Should().Be(PermissionDecision.Deny);
        actual.Describe().Should().Be("deny read access on '**/.env'");
    }

    [Fact]
    public void Describe_Should_LeaveOutAPatternThatIsNotGiven()
    {
        PermissionRule.ForTool("git", PermissionDecision.Ask).Describe().Should().Be("ask the tool 'git'");
        PermissionRule.ForAccess(ToolAccess.Execute, PermissionDecision.Deny).Describe().Should().Be("deny execute access");
    }

    [Fact]
    public void Rules_Should_BeEqual_When_TheySayTheSame()
    {
        var first = PermissionRule.ForAccess(ToolAccess.Write, PermissionDecision.Ask, "docs/**");
        var second = PermissionRule.ForAccess(ToolAccess.Write, PermissionDecision.Ask, "docs/**");

        first.Should().Be(second);
        first.Should().NotBe(PermissionRule.ForAccess(ToolAccess.Write, PermissionDecision.Deny, "docs/**"));
    }

    [Fact]
    public void Factories_Should_Throw_When_ANameOrAPatternIsBlank()
    {
        var blankTool = () => PermissionRule.ForTool(" ", PermissionDecision.Allow);
        var blankToolPattern = () => PermissionRule.ForTool("git", PermissionDecision.Allow, " ");
        var blankAccessPattern = () => PermissionRule.ForAccess(ToolAccess.Read, PermissionDecision.Deny, string.Empty);

        blankTool.Should().Throw<ArgumentException>();
        blankToolPattern.Should().Throw<ArgumentException>();
        blankAccessPattern.Should().Throw<ArgumentException>();
    }
}
