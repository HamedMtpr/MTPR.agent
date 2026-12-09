using System.Text.Json;
using System.Xml.Linq;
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
using MTPR.Agent.Core.Runners;
using MTPR.Agent.Core.Tests.TestDoubles;
using MTPR.Agent.Core.Tests.Tools;
using MTPR.Agent.Core.Tools;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Reviewers;

[Trait("Category", "EndToEnd")]
public sealed partial class IndependentReviewEndToEndTests : WorkspaceTestBase, IDisposable
{
    public new void Dispose()
    {
        var gitDirectory = PathOf(".git");
        if (Directory.Exists(gitDirectory))
        {
            foreach (var file in Directory.EnumerateFiles(gitDirectory, "*", SearchOption.AllDirectories))
            {
                File.SetAttributes(file, FileAttributes.Normal);
            }
        }

        base.Dispose();
    }

    [Fact]
    [Trait("Category", "RealDotnet")]
    public async Task RealChangesAndCoverage_GateIndependentReviewAndCompletion()
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        timeout.CancelAfter(TestTimeLimits.RealDotnet);
        var token = timeout.Token;
        var packages = Environment.GetEnvironmentVariable("NUGET_PACKAGES");
        if (string.IsNullOrWhiteSpace(packages))
        {
            packages = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".nuget", "packages");
        }

        var config = new XDocument(new XElement("configuration", new XElement("packageSources", new XElement("clear"),
            new XElement("add", new XAttribute("key", "cache"), new XAttribute("value", packages))),
            new XElement("auditSources", new XElement("clear"))));
        Directory.CreateDirectory(PathOf("src"));
        Directory.CreateDirectory(PathOf("tests"));
        await File.WriteAllTextAsync(PathOf("NuGet.Config"), config.ToString(), token);
        await File.WriteAllTextAsync(PathOf(".gitignore"), "bin/\nobj/\nTestResults/\n", token);
        await File.WriteAllTextAsync(PathOf("src/App.csproj"), "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup></Project>", token);
        await File.WriteAllTextAsync(PathOf("src/Calculator.cs"), "public static class Calculator { public static int Add(int a, int b) => a - b; }", token);
        await File.WriteAllTextAsync(PathOf("tests/App.Tests.csproj"), """
            <Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net10.0</TargetFramework><IsTestProject>true</IsTestProject></PropertyGroup>
            <ItemGroup><PackageReference Include="Microsoft.NET.Test.Sdk" Version="18.12.0" /><PackageReference Include="xunit.v3" Version="3.2.2" />
            <PackageReference Include="xunit.runner.visualstudio" Version="3.1.4" /><PackageReference Include="coverlet.collector" Version="10.1.1" />
            <ProjectReference Include="../src/App.csproj" /></ItemGroup></Project>
            """, token);
        await File.WriteAllTextAsync(PathOf("tests/AcceptanceTests.cs"), "public class AcceptanceTests { [Xunit.Fact] public void Adds() => Xunit.Assert.Equal(3, Calculator.Add(1, 2)); }", token);
        var commands = new ProcessCommandRunner();
        foreach (var arguments in new[] { new[] { "init" }, ["config", "user.email", "test@example.invalid"], ["config", "user.name", "Test"], ["add", "."], ["commit", "-m", "baseline"] })
        {
            var result = await commands.RunAsync("git", arguments, Root, token);
            result.ExitCode.Should().Be(0, result.Output);
        }

        var session = new CodingSession();
        session.SetTaskRequirements("Fix Calculator.Add to return the sum.");
        var approval = new StubApprovalService(true);
        const string target = """{"target":"tests/App.Tests.csproj"}""";
        var initialTests = new RunTestsTool(PathPolicy, commands, approval, Root, session, new TestFailureParser(), new BuildDiagnosticParser());
        var regression = await initialTests.ExecuteAsync(CreateCall("run_tests", target), token);
        regression.Status.Should().Be(ToolStatus.Failed);
        regression.Content.Should().Contain("AcceptanceTests.Adds");
        var write = new ChangeTrackingTool(new WriteFileTool(PathPolicy, approval), session, Root, commands);
        var writeResult = await write.ExecuteAsync(CreateCall("write_file", """{"path":"src/Calculator.cs","content":"public static class Calculator { public static int Add(int a, int b) => a + b; }"}"""), token);
        writeResult.Status.Should().Be(ToolStatus.Succeeded);
        var collector = new ReviewChangeInputCollector(commands, session);
        var build = new BuildProjectTool(PathPolicy, commands, approval, Root, session, new BuildDiagnosticParser());
        var tests = new RunTestsTool(PathPolicy, commands, approval, Root, session, new TestFailureParser(), new BuildDiagnosticParser(), collector);
        (await build.ExecuteAsync(CreateCall("build_project", target), token)).Status.Should().Be(ToolStatus.Succeeded);
        var testResult = await tests.ExecuteAsync(CreateCall("run_tests", target), token);
        testResult.Status.Should().Be(ToolStatus.Succeeded, testResult.Content);
        session.TestCoverage.Should().NotBeNull();

        var model = Substitute.For<ILanguageModel>();
        var response = """{"complete":true,"issues":[]}""";
        model.CompleteAsync(Arg.Any<LanguageModelRequest>(), Arg.Any<CancellationToken>())
            .Returns(_ => new LanguageModelResponse(response, FinishReason.Stop, null));
        var git = Substitute.For<IGitAnalyzer>();
        git.AnalyzeAsync(Root, Arg.Any<CancellationToken>()).Returns(GitInfo.NotRepository);
        var reviewer = new CodeReviewer(git, Substitute.For<IGitDiffAnalyzer>(), Substitute.For<ICodeQualityAnalyzer>(),
            Substitute.For<ICoverageAnalyzer>(), changeInputCollector: collector,
            substantiveReviewer: new SubstantiveReviewer(model, new AgentOptions("model")));
        var review = new ReviewCodeTool(session, reviewer, Root);
        var evaluator = Substitute.For<ICompiledSourceEvaluator>();
        evaluator.EvaluateAsync(Root, "tests/App.Tests.csproj", Arg.Any<CancellationToken>()).Returns(new HashSet<string> { "src/Calculator.cs" });
        var completion = new CompleteTaskTool(session, new VerifiedChangesCompletionCriteria(Root, new SolutionParser(), new ProjectParser(), evaluator, collector));

        var currentCoverage = session.TestCoverage;
        session.SetTestCoverage(null);
        await review.ExecuteAsync(CreateCall("review_code", "{}"), token);
        (await completion.ExecuteAsync(CreateCall("complete_task", "{}"), token)).Status.Should().Be(ToolStatus.Failed);
        await model.DidNotReceive().CompleteAsync(Arg.Any<LanguageModelRequest>(), Arg.Any<CancellationToken>());
        session.SetTestCoverage(currentCoverage);

        await review.ExecuteAsync(CreateCall("review_code", "{}"), token);
        session.Review!.IncompleteReasons.Should().BeEmpty();
        var accepted = await completion.ExecuteAsync(CreateCall("complete_task", "{}"), token);
        accepted.Status.Should().Be(ToolStatus.Succeeded, accepted.Content);
        await model.Received(1).CompleteAsync(Arg.Is<LanguageModelRequest>(request =>
            request.Messages.Count == 2 && request.Messages[1].Content.Contains("Calculator.cs")
            && request.Messages[1].Content.Contains("Fix Calculator.Add") && request.Messages[1].Content.Contains("Current-run coverage")), Arg.Any<CancellationToken>());

        response = """{"complete":false,"issues":[]}""";
        await review.ExecuteAsync(CreateCall("review_code", "{}"), token);
        (await completion.ExecuteAsync(CreateCall("complete_task", "{}"), token)).Status.Should().Be(ToolStatus.Failed);
        session.Review!.IncompleteReasons.Should().Contain(reason => reason.Contains("independent review failed"));

        response = """{"complete":true,"issues":[{"severity":"Error","category":"PotentialRegression","description":"Regression detected","location":"src/Calculator.cs"}]}""";
        await review.ExecuteAsync(CreateCall("review_code", "{}"), token);
        (await completion.ExecuteAsync(CreateCall("complete_task", "{}"), token)).Status.Should().Be(ToolStatus.Failed);
        session.Review!.Issues.Should().Contain(issue => issue.Description == "Regression detected");

        response = """{"complete":true,"issues":[]}""";
        await review.ExecuteAsync(CreateCall("review_code", "{}"), token);
        await File.AppendAllTextAsync(PathOf("src/Calculator.cs"), " ", token);
        var stale = await completion.ExecuteAsync(CreateCall("complete_task", "{}"), token);
        stale.Status.Should().Be(ToolStatus.Failed);
        stale.Content.Should().Contain("differ from the reviewed input");
    }
}
