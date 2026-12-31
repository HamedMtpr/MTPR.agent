using MTPR.Agent.Core.Abstractions.Coding;
using MTPR.Agent.Core.Models.Coding;
using MTPR.Agent.Core.Models.Engineering;
using MTPR.Agent.Core.Policies;
using MTPR.Agent.Core.Tests.TestDoubles;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Engineering;

public sealed class EngineeringCompletionCriteriaTests : UnitTest
{
    private readonly CodingSession session = new();
    private readonly ICompletionCriteria inner = Substitute.For<ICompletionCriteria>();

    [Fact]
    public async Task GetUnmetAsync_Should_AddTheEvidenceOfTheKind_ToTheCriteriaOfEveryCodingTask()
    {
        session.SetTaskKind(EngineeringTaskKind.Feature);
        inner.GetUnmetAsync(session, TestContext.Current.CancellationToken)
            .Returns(Task.FromResult<IReadOnlyList<string>>(["The build must pass after the last change (current state: NotRun)."]));

        var actual = await new EngineeringCompletionCriteria(inner).GetUnmetAsync(session, TestContext.Current.CancellationToken);

        actual.Should().Equal(
            "The build must pass after the last change (current state: NotRun).",
            "The task has no plan. Record its steps with update_plan and finish them.");
    }

    [Fact]
    public async Task GetUnmetAsync_Should_ReturnNothing_When_CriteriaAndEvidenceAreMet()
    {
        session.SetTaskKind(EngineeringTaskKind.Feature);
        session.SetPlan([new("Add the model", PlanStepStatus.Done)]);
        inner.GetUnmetAsync(session, Arg.Any<CancellationToken>()).Returns(Task.FromResult<IReadOnlyList<string>>([]));

        var actual = await new EngineeringCompletionCriteria(inner).GetUnmetAsync(session, TestContext.Current.CancellationToken);

        actual.Should().BeEmpty();
    }

    [Fact]
    public async Task GetUnmetAsync_Should_AskTheFileSystemOfTheWorkspace_WhetherTwoTargetsAreOne()
    {
        var workspace = Path.Combine(Path.GetTempPath(), $"mtpr-criteria-{Guid.NewGuid():N}");
        var project = Directory.CreateDirectory(Path.Combine(workspace, "tests")).FullName;

        try
        {
            await File.WriteAllTextAsync(Path.Combine(project, "App.Tests.csproj"), "<Project />", TestContext.Current.CancellationToken);
            session.SetTaskKind(EngineeringTaskKind.Refactoring);
            session.RecordTestRun(new(0, "tests/App.Tests.csproj", string.Empty, true, 5, []), []);
            session.RecordChange("src/Order.cs");
            session.RecordTestRun(new(1, "TESTS/App.Tests.csproj", string.Empty, true, 5, []), []);

            var actual = await new EngineeringCompletionCriteria(new StubCompletionCriteria(), workspaceRoot: workspace)
                .GetUnmetAsync(session, TestContext.Current.CancellationToken);

            actual.Should().HaveCount(File.Exists(Path.Combine(workspace, "TESTS", "App.Tests.csproj")) ? 0 : 1);
        }
        finally
        {
            TestDirectory.Delete(workspace);
        }
    }

    [Fact]
    public async Task GetUnmetAsync_Should_ChangeNothing_When_TaskIsGeneral()
    {
        IReadOnlyList<string> unmet = ["The tests must pass after the last change (current state: Failed)."];
        inner.GetUnmetAsync(session, Arg.Any<CancellationToken>()).Returns(Task.FromResult(unmet));

        var actual = await new EngineeringCompletionCriteria(inner).GetUnmetAsync(session, TestContext.Current.CancellationToken);

        actual.Should().Equal(unmet);
    }

    [Fact]
    public async Task GetUnmetAsync_Should_NeedAPullRequest_When_TheHostRequiresOne()
    {
        inner.GetUnmetAsync(session, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<string>>(["The review must be performed."]));
        var criteria = new EngineeringCompletionCriteria(inner, requirePullRequest: true);

        var before = await criteria.GetUnmetAsync(session, TestContext.Current.CancellationToken);
        session.SetPullRequest(new PullRequestDraft("Title", "Body"));
        var prepared = await criteria.GetUnmetAsync(session, TestContext.Current.CancellationToken);
        session.RecordChange("src/Order.cs");
        var afterChange = await criteria.GetUnmetAsync(session, TestContext.Current.CancellationToken);

        // The pull request comes last, because it can only be prepared for changes that are verified.
        before.Should().Equal(
            "The review must be performed.",
            "No pull request is prepared for the current changes. Call prepare_pull_request after the last test run and the review.");
        prepared.Should().Equal("The review must be performed.");
        afterChange.Should().HaveCount(2);
    }

    [Fact]
    public async Task GetUnmetAsync_Should_NotNeedAPullRequest_When_TheHostDoesNotRequireOne()
    {
        inner.GetUnmetAsync(session, Arg.Any<CancellationToken>()).Returns(Task.FromResult<IReadOnlyList<string>>([]));

        var actual = await new EngineeringCompletionCriteria(inner).GetUnmetAsync(session, TestContext.Current.CancellationToken);

        actual.Should().BeEmpty();
    }

    [Fact]
    public async Task GetUnmetAsync_Should_Throw_When_SessionIsNull()
    {
        var act = () => new EngineeringCompletionCriteria(inner).GetUnmetAsync(null!, TestContext.Current.CancellationToken);

        await act.Should().ThrowAsync<ArgumentNullException>();
    }
}
