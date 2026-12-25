using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Abstractions.Coding;
using MTPR.Agent.Core.Models.Coding;
using MTPR.Agent.Core.Parsers;
using MTPR.Agent.Core.Policies;
using MTPR.Agent.Core.Tools;

namespace MTPR.Agent.Core.Tests.Tools;

public sealed class CompleteTaskToolTests : WorkspaceTestBase
{
    private readonly CodingSession session = new();

    [Fact]
    public async Task ExecuteAsync_Should_Fail_When_CriteriaAreUnmet()
    {
        session.RecordChange();
        var tool = new CompleteTaskTool(session, new VerifiedChangesCompletionCriteria(Root, new SolutionParser(), new ProjectParser()));

        var actual = await tool.ExecuteAsync(CreateCall("complete_task", "{}"), TestContext.Current.CancellationToken);

        actual.Status.Should().Be(ToolStatus.Failed);
        actual.Content.Should().NotBeEmpty();
    }

    [Fact]
    public async Task ExecuteAsync_Should_Succeed_When_ChangesAreVerified()
    {
        await File.WriteAllTextAsync(Path.Combine(Root, "App.csproj"), "<Project />", TestContext.Current.CancellationToken);
        session.RecordChange("Program.cs");
        session.RecordBuild(succeeded: true);
        session.RecordTests(succeeded: true, testCount: 1);
        session.SetReview(new ReviewReport([], "Reviewed."));
        var evaluator = Substitute.For<ICompiledSourceEvaluator>();
        evaluator.EvaluateAsync(Root, "App.csproj", Arg.Any<CancellationToken>()).Returns(new HashSet<string> { "Program.cs" });
        var tool = new CompleteTaskTool(session, new VerifiedChangesCompletionCriteria(Root, new SolutionParser(), new ProjectParser(), evaluator));

        var actual = await tool.ExecuteAsync(CreateCall("complete_task", "{}"), TestContext.Current.CancellationToken);

        actual.Status.Should().Be(ToolStatus.Succeeded);
        actual.Content.Should().Contain("Give the final answer, in the same language as the message of the user.");
        tool.Definition.Name.Should().Be("complete_task");
    }
}
