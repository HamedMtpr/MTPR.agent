using System.Xml.Linq;
using MTPR.Agent.Core.Abstractions;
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
using MTPR.Agent.Core.Tools;

namespace MTPR.Agent.Core.Tests.Reviewers;

public partial class IndependentReviewEndToEndTests
{
    private const string missingCoverage = "Coverage is missing for one or more changed production files.";

    private const string libraryProject =
        """<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup></Project>""";

    [Fact]
    [Trait("Category", "RealDotnet")]
    public async Task RealChangeMissingFromCoverage_BlocksIndependentReviewAndCompletion()
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        timeout.CancelAfter(TimeSpan.FromMinutes(3));
        var token = timeout.Token;
        var commands = new ProcessCommandRunner();
        await createCoveredBaselineAsync(commands, token);

        // The change is made outside the agent tools and staged, so only Git reveals it. The tested target
        // does not reference its project, so the real coverage report of the test run cannot contain it.
        Directory.CreateDirectory(PathOf("extras"));
        await File.WriteAllTextAsync(PathOf("extras/Extras.csproj"), libraryProject, token);
        await File.WriteAllTextAsync(PathOf("extras/Multiplier.cs"), "public static class Multiplier { public static int Multiply(int a, int b) => a * b; }", token);
        var staged = await commands.RunAsync("git", ["add", "extras"], Root, token);
        staged.ExitCode.Should().Be(0, staged.Output);

        var session = new CodingSession();
        session.SetTaskRequirements("Add Multiplier.Multiply and verify it with tests.");
        var approval = new StubApprovalService(true);
        const string target = """{"target":"tests/App.Tests.csproj"}""";
        var collector = new ReviewChangeInputCollector(commands, session);
        var build = new BuildProjectTool(PathPolicy, commands, approval, Root, session, new BuildDiagnosticParser());
        var tests = new RunTestsTool(PathPolicy, commands, approval, Root, session, new TestFailureParser(), new BuildDiagnosticParser(), collector);
        LanguageModelRequest? reviewed = null;
        var model = Substitute.For<ILanguageModel>();
        model.CompleteAsync(Arg.Do<LanguageModelRequest>(request => reviewed = request), Arg.Any<CancellationToken>())
            .Returns(new LanguageModelResponse("""{"complete":true,"issues":[]}""", FinishReason.Stop, null));
        var git = Substitute.For<IGitAnalyzer>();
        git.AnalyzeAsync(Root, Arg.Any<CancellationToken>()).Returns(GitInfo.NotRepository);
        var reviewer = new CodeReviewer(git, Substitute.For<IGitDiffAnalyzer>(), Substitute.For<ICodeQualityAnalyzer>(),
            Substitute.For<ICoverageAnalyzer>(), changeInputCollector: collector,
            substantiveReviewer: new SubstantiveReviewer(model, new AgentOptions("model")));
        var review = new ReviewCodeTool(session, reviewer, Root);
        var completion = new CompleteTaskTool(session,
            new VerifiedChangesCompletionCriteria(Root, new SolutionParser(), new ProjectParser(), reviewInputCollector: collector));

        (await build.ExecuteAsync(CreateCall("build_project", target), token)).Status.Should().Be(ToolStatus.Succeeded);
        var uncoveredRun = await tests.ExecuteAsync(CreateCall("run_tests", target), token);
        uncoveredRun.Status.Should().Be(ToolStatus.Succeeded, uncoveredRun.Content);
        session.ChangedPaths.Should().BeEmpty();
        session.TestCoverage.Should().NotBeNull();
        session.TestCoverage!.Reports.Should().ContainSingle().Which.Should().Contain("Calculator.cs").And.NotContain("Multiplier.cs");

        // The build and the tests pass, so the missing coverage is the only reason that blocks completion.
        (await review.ExecuteAsync(CreateCall("review_code", "{}"), token)).Status.Should().Be(ToolStatus.Succeeded);
        session.Review!.IncompleteReasons.Should().Contain($"Current-run coverage is unavailable: {missingCoverage}");
        var blocked = await completion.ExecuteAsync(CreateCall("complete_task", "{}"), token);
        blocked.Status.Should().Be(ToolStatus.Failed);
        blocked.Content.Should().StartWith("The code review is incomplete:").And.Contain(missingCoverage).And.NotContain(Environment.NewLine);
        await model.DidNotReceive().CompleteAsync(Arg.Any<LanguageModelRequest>(), Arg.Any<CancellationToken>());

        // Covering the same file with a real test supplies its coverage, and only then is completion accepted.
        await File.WriteAllTextAsync(PathOf("tests/App.Tests.csproj"), createTestProject("../src/App.csproj", "../extras/Extras.csproj"), token);
        await File.WriteAllTextAsync(PathOf("tests/MultiplierTests.cs"), "public class MultiplierTests { [Xunit.Fact] public void Multiplies() => Xunit.Assert.Equal(6, Multiplier.Multiply(2, 3)); }", token);
        (await build.ExecuteAsync(CreateCall("build_project", target), token)).Status.Should().Be(ToolStatus.Succeeded);
        var coveredRun = await tests.ExecuteAsync(CreateCall("run_tests", target), token);
        coveredRun.Status.Should().Be(ToolStatus.Succeeded, coveredRun.Content);
        session.TestCoverage.Should().NotBeNull();
        session.TestCoverage!.Reports.Should().ContainSingle().Which.Should().Contain("Multiplier.cs");

        (await review.ExecuteAsync(CreateCall("review_code", "{}"), token)).Status.Should().Be(ToolStatus.Succeeded);
        session.Review!.IncompleteReasons.Should().BeEmpty();
        var accepted = await completion.ExecuteAsync(CreateCall("complete_task", "{}"), token);
        accepted.Status.Should().Be(ToolStatus.Succeeded, accepted.Content);
        await model.Received(1).CompleteAsync(Arg.Any<LanguageModelRequest>(), Arg.Any<CancellationToken>());
        reviewed!.Messages[1].Content.Should().Contain("Add Multiplier.Multiply").And.MatchRegex(@"Current-run coverage.*Multiplier\.cs");
    }

    private static string createTestProject(params string[] references) =>
        """<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net10.0</TargetFramework><IsTestProject>true</IsTestProject></PropertyGroup><ItemGroup>"""
        + """<PackageReference Include="Microsoft.NET.Test.Sdk" Version="18.12.0" /><PackageReference Include="xunit.v3" Version="3.2.2" />"""
        + """<PackageReference Include="xunit.runner.visualstudio" Version="3.1.4" /><PackageReference Include="coverlet.collector" Version="10.1.1" />"""
        + string.Concat(references.Select(reference => $"""<ProjectReference Include="{reference}" />"""))
        + "</ItemGroup></Project>";

    private async Task createCoveredBaselineAsync(ProcessCommandRunner commands, CancellationToken token)
    {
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
        await File.WriteAllTextAsync(PathOf("src/App.csproj"), libraryProject, token);
        await File.WriteAllTextAsync(PathOf("src/Calculator.cs"), "public static class Calculator { public static int Add(int a, int b) => a + b; }", token);
        await File.WriteAllTextAsync(PathOf("tests/App.Tests.csproj"), createTestProject("../src/App.csproj"), token);
        await File.WriteAllTextAsync(PathOf("tests/CalculatorTests.cs"), "public class CalculatorTests { [Xunit.Fact] public void Adds() => Xunit.Assert.Equal(5, Calculator.Add(2, 3)); }", token);
        foreach (var arguments in new[] { new[] { "init" }, ["config", "user.email", "test@example.invalid"], ["config", "user.name", "Test"], ["add", "."], ["commit", "-m", "baseline"] })
        {
            var result = await commands.RunAsync("git", arguments, Root, token);
            result.ExitCode.Should().Be(0, result.Output);
        }
    }
}
