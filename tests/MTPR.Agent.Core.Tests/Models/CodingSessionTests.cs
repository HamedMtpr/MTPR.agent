using MTPR.Agent.Core.Models.Coding;
using Mtpr.TestUtilities;
using AwesomeAssertions;

namespace MTPR.Agent.Core.Tests.Models;
public sealed class CodingSessionTests : UnitTest
{
    private readonly CodingSession session = new();
    [Fact]
    public void NewSession_Should_HaveNoRunsAndEmptyPlan()
    {
        session.Plan.Should().BeEmpty();
        session.Build.Should().Be(VerificationState.NotRun);
        session.Tests.Should().Be(VerificationState.NotRun);
    }
    [Fact]
    public void RecordBuild_Should_StorePassedOrFailed()
    {
        session.RecordBuild(true);
        session.Build.Should().Be(VerificationState.Passed);
        session.RecordBuild(false);
        session.Build.Should().Be(VerificationState.Failed);
    }
    [Fact]
    public void RecordTests_Should_StorePassedOrFailed()
    {
        session.RecordTests(true, 1);
        session.Tests.Should().Be(VerificationState.Passed);
        session.RecordTests(false, 1);
        session.Tests.Should().Be(VerificationState.Failed);
    }
    [Fact]
    public void RecordChange_Should_ResetBuildAndTests()
    {
        session.RecordBuild(true);
        session.RecordTests(true, 1, "T.csproj");
        session.RecordChange();
        session.TestCount.Should().Be(0);
        session.TestTarget.Should().BeEmpty();
        session.BuildTarget.Should().BeEmpty();
        session.Build.Should().Be(VerificationState.NotRun);
        session.Tests.Should().Be(VerificationState.NotRun);
    }
    [Fact]
    public void RecordChange_Should_KeepChangedPaths_When_ResultsAreReset()
    {
        session.RecordChange("a.cs");
        session.RecordChange();
        session.ChangedPaths.Should().Equal("a.cs", string.Empty);
    }
    [Fact]
    public void SetPlan_Should_ReplacePlan()
    {
        session.SetPlan([new PlanStep("Write code", PlanStepStatus.Done)]);
        session.Plan.Should().ContainSingle().Which.Description.Should().Be("Write code");
    }
    [Fact]
    public void SetPlan_Should_Throw_When_StepsAreNull()
    {
        var act = () => session.SetPlan(null!);
        act.Should().Throw<ArgumentNullException>();
    }
    [Fact]
    public void SetReview_Should_StoreReviewReport()
    {
        var report = new ReviewReport([], "No issues.");
        session.SetReview(report);
        session.Review.Should().BeSameAs(report);
    }
    [Fact]
    public void SetReview_Should_Throw_When_ReportIsNull()
    {
        var act = () => session.SetReview(null!);
        act.Should().Throw<ArgumentNullException>();
    }
    [Fact]
    public void Review_Should_BeNull_Initially()
    {
        session.Review.Should().BeNull();
    }
    [Fact]
    public void RecordChange_Should_InvalidateReview()
    {
        session.SetReview(new ReviewReport([], "Reviewed."));
        session.RecordChange("Program.cs");
        session.Review.Should().BeNull();
    }
}
