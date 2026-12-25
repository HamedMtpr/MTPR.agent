using MTPR.Agent.Core.Models.Engineering;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Hosting.Tests;

public sealed class SessionTaskTests : UnitTest
{
    [Fact]
    public void Coding_Should_KeepTheTask_AndHaveNoIdentifier()
    {
        var actual = SessionTask.Coding("Add a farewell.");

        actual.Kind.Should().Be(SessionTaskKind.Coding);
        actual.Text.Should().Be("Add a farewell.");
        actual.EngineeringKind.Should().Be(EngineeringTaskKind.General);
        actual.Target.Should().BeEmpty();
        actual.Identifier.Should().BeEmpty();
        actual.StartsConversation.Should().BeFalse();
    }

    [Fact]
    public void Message_Should_KeepItsText_AndSayWhetherItStartsAConversation()
    {
        var next = SessionTask.Message("Now add a test.");
        var first = SessionTask.Message("Add a farewell.", startsConversation: true);

        next.Kind.Should().Be(SessionTaskKind.Message);
        next.Text.Should().Be("Now add a test.");
        next.Identifier.Should().BeEmpty();
        next.StartsConversation.Should().BeFalse();
        first.StartsConversation.Should().BeTrue();
        first.Should().NotBe(SessionTask.Message("Add a farewell."));
    }

    [Fact]
    public void Engineering_Should_TakeTheTaskAsTheAgentTakesIt()
    {
        var actual = SessionTask.Engineering("Fix the paging.", EngineeringTaskKind.BugFix, "  tests/Paging.Tests/Paging.Tests.csproj  ", "paging");

        actual.Kind.Should().Be(SessionTaskKind.Engineering);
        actual.Text.Should().Be("Fix the paging.");
        actual.EngineeringKind.Should().Be(EngineeringTaskKind.BugFix);
        actual.Target.Should().Be("tests/Paging.Tests/Paging.Tests.csproj");
        actual.Identifier.Should().Be("paging");
        actual.ToEngineeringTask().Should().Be(new EngineeringTask("Fix the paging.", EngineeringTaskKind.BugFix, "tests/Paging.Tests/Paging.Tests.csproj", "paging"));
    }

    [Fact]
    public void Engineering_Should_CreateAnIdentifier_WhenNoneIsGiven()
    {
        var actual = SessionTask.Engineering("Explain the sample.");

        actual.EngineeringKind.Should().Be(EngineeringTaskKind.General);
        actual.Target.Should().BeEmpty();
        actual.Identifier.Should().MatchRegex("^[0-9a-f]{32}$");
    }

    [Fact]
    public void Engineering_Should_RefuseATaskThatTheAgentRefuses()
    {
        var withBadIdentifier = () => SessionTask.Engineering("Fix the paging.", identifier: "not an identifier");
        var withoutText = () => SessionTask.Engineering(" ");

        withBadIdentifier.Should().Throw<ArgumentException>().WithParameterName("id");
        withoutText.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Continue_Should_NameTheTaskThatItContinues()
    {
        var actual = SessionTask.Continue("paging");

        actual.Kind.Should().Be(SessionTaskKind.Continuation);
        actual.Text.Should().BeEmpty();
        actual.Identifier.Should().Be("paging");
    }

    [Fact]
    public void Tasks_Should_NeedTheirText()
    {
        var coding = () => SessionTask.Coding(" ");
        var message = () => SessionTask.Message(" ");
        var continuation = () => SessionTask.Continue("");

        coding.Should().Throw<ArgumentException>().WithParameterName("text");
        message.Should().Throw<ArgumentException>().WithParameterName("text");
        continuation.Should().Throw<ArgumentException>().WithParameterName("identifier");
    }

    [Fact]
    public void Workflow_Should_NameTheWorkflow_AndKeepItsInput()
    {
        var actual = SessionTask.Workflow("dotnet.verify-module", "Billing");

        actual.Kind.Should().Be(SessionTaskKind.Workflow);
        actual.Text.Should().Be("Billing");
        actual.Identifier.Should().Be("dotnet.verify-module");
        actual.EngineeringKind.Should().Be(EngineeringTaskKind.General);
        actual.Target.Should().BeEmpty();
    }

    [Fact]
    public void Workflow_Should_RefuseAWorkflowThatDoesNotExist_AndAnEmptyInput()
    {
        var unknown = () => SessionTask.Workflow("dotnet.format", "Billing");
        var empty = () => SessionTask.Workflow("dotnet.verify-module", " ");

        unknown.Should().Throw<ArgumentException>().WithParameterName("name").WithMessage("No workflow is named 'dotnet.format'. The workflows are: dotnet.verify-module.*");
        empty.Should().Throw<ArgumentException>().WithParameterName("input");
    }
}
