using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Abstractions.Coding;
using MTPR.Agent.Core.Abstractions.Repositories;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Models.Coding;
using MTPR.Agent.Core.Models.Repositories;
using MTPR.Agent.Core.Options;
using MTPR.Agent.Core.Parsers;
using MTPR.Agent.Core.Policies;
using MTPR.Agent.Core.Reviewers;
using MTPR.Agent.Core.Tests.TestDoubles;
using MTPR.Agent.Core.Tests.Tools;
using MTPR.Agent.Core.Tools;

namespace MTPR.Agent.Core.Tests.Reviewers;

public sealed class IndependentReviewFlowTests : WorkspaceTestBase
{
    [Fact]
    public async Task Completion_RequiresCurrentCoverageAndIndependentReview()
    {
        await File.WriteAllTextAsync(PathOf("App.csproj"), "<Project />", TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(PathOf("notes.txt"), "changed", TestContext.Current.CancellationToken);
        var session = new CodingSession();
        session.SetTaskRequirements("Update the notes");
        session.RecordChange("notes.txt");
        session.RecordBuild(true, "App.csproj");
        var changes = new ReviewChangeInput("patch", "", []);
        var collector = Substitute.For<IReviewChangeInputCollector>();
        collector.CollectAsync(Root, Arg.Any<CancellationToken>()).Returns(_ => changes);
        var runner = Substitute.For<ICommandRunner>();
        string? outputDirectory = null;
        runner.RunAsync("dotnet", Arg.Any<IReadOnlyList<string>>(), Root, Arg.Any<CancellationToken>()).Returns(call =>
        {
            var arguments = call.ArgAt<IReadOnlyList<string>>(1);
            outputDirectory = arguments[arguments.ToList().IndexOf("--results-directory") + 1];
            Directory.CreateDirectory(outputDirectory);
            File.WriteAllText(Path.Combine(outputDirectory, "coverage.cobertura.xml"),
                "<coverage lines-valid=\"1\" lines-covered=\"1\" branches-valid=\"0\" branches-covered=\"0\"><packages /></coverage>");
            return Task.FromResult(new CommandResult(0, "Passed! - Failed: 0, Passed: 1, Skipped: 0, Total: 1"));
        });
        var model = Substitute.For<ILanguageModel>();
        model.CompleteAsync(Arg.Any<LanguageModelRequest>(), Arg.Any<CancellationToken>())
            .Returns(new LanguageModelResponse("""{"complete":true,"issues":[]}""", FinishReason.Stop, null));
        var git = Substitute.For<IGitAnalyzer>();
        git.AnalyzeAsync(Root, Arg.Any<CancellationToken>()).Returns(GitInfo.NotRepository);
        var reviewer = new CodeReviewer(git, Substitute.For<IGitDiffAnalyzer>(), Substitute.For<ICodeQualityAnalyzer>(),
            Substitute.For<ICoverageAnalyzer>(), changeInputCollector: collector,
            substantiveReviewer: new SubstantiveReviewer(model, new AgentOptions("model")));
        var criteria = new VerifiedChangesCompletionCriteria(Root, new SolutionParser(), new ProjectParser(), reviewInputCollector: collector);

        try
        {
            var testTool = new RunTestsTool(PathPolicy, runner, new StubApprovalService(true), Root, session,
                new TestFailureParser(), new BuildDiagnosticParser(), collector);
            var testResult = await testTool.ExecuteAsync(CreateCall("run_tests", """{"target":"App.csproj"}"""), TestContext.Current.CancellationToken);
            testResult.Status.Should().Be(ToolStatus.Succeeded);

            await new ReviewCodeTool(session, reviewer, Root).ExecuteAsync(CreateCall("review_code", "{}"), TestContext.Current.CancellationToken);
            var completion = new CompleteTaskTool(session, criteria);
            var accepted = await completion.ExecuteAsync(CreateCall("complete_task", "{}"), TestContext.Current.CancellationToken);
            accepted.Status.Should().Be(ToolStatus.Succeeded);

            changes = changes with { WorkingTreeDiff = "changed after review" };
            var stale = await completion.ExecuteAsync(CreateCall("complete_task", "{}"), TestContext.Current.CancellationToken);
            stale.Status.Should().Be(ToolStatus.Failed);
            stale.Content.Should().Contain("differ from the reviewed input");
        }
        finally
        {
            if (outputDirectory is not null && Directory.Exists(outputDirectory))
            {
                Directory.Delete(outputDirectory, true);
            }
        }
    }
}
