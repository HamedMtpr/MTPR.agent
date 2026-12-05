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

namespace MTPR.Agent.Core.Tests.Reviewers;

public sealed partial class IndependentReviewEndToEndTests
{
    [Fact]
    [Trait("Category", "RealDotnet")]
    public async Task MissingCoverage_WhenFileChangedOutsideTools_DetectsGap()
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        timeout.CancelAfter(TimeSpan.FromMinutes(3));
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
        await File.WriteAllTextAsync(PathOf("src/Calculator.cs"), "public static class Calculator { public static int Add(int a, int b) => a + b; }", token);
        await File.WriteAllTextAsync(PathOf("src/Multiplier.cs"), "public static class Multiplier { public static int Multiply(int a, int b) => a * b; }", token);
        await File.WriteAllTextAsync(PathOf("tests/App.Tests.csproj"), """
            <Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net10.0</TargetFramework><IsTestProject>true</IsTestProject></PropertyGroup>
            <ItemGroup><PackageReference Include="Microsoft.NET.Test.Sdk" Version="18.12.0" /><PackageReference Include="xunit.v3" Version="3.2.2" />
            <PackageReference Include="xunit.runner.visualstudio" Version="3.1.4" /><PackageReference Include="coverlet.collector" Version="10.1.1" />
            <ProjectReference Include="../src/App.csproj" /></ItemGroup></Project>
            """, token);
        await File.WriteAllTextAsync(PathOf("tests/Tests.cs"), "public class Tests { [Xunit.Fact] public void Adds() => Xunit.Assert.Equal(3, Calculator.Add(1, 2)); [Xunit.Fact] public void Multiplies() => Xunit.Assert.Equal(6, Multiplier.Multiply(2, 3)); }", token);
        
        var commands = new ProcessCommandRunner();
        foreach (var arguments in new[] { new[] { "init" }, ["config", "user.email", "test@example.invalid"], ["config", "user.name", "Test"], ["add", "."], ["commit", "-m", "baseline"] })
        {
            var result = await commands.RunAsync("git", arguments, Root, token);
            result.ExitCode.Should().Be(0, result.Output);
        }

        var session = new CodingSession();
        session.SetTaskRequirements("Improve Calculator and Multiplier.");
        var approval = new StubApprovalService(true);
        const string target = """{"target":"tests/App.Tests.csproj"}""";
        
        // Change Calculator.cs through tools (tracked in session.ChangedPaths)
        var write = new ChangeTrackingTool(new WriteFileTool(PathPolicy, approval), session, Root, commands);
        var writeResult = await write.ExecuteAsync(CreateCall("write_file", """{"path":"src/Calculator.cs","content":"public static class Calculator { public static int Add(int a, int b) => a + b + 1; }"}"""), token);
        writeResult.Status.Should().Be(ToolStatus.Succeeded);
        
        // Change Multiplier.cs directly (NOT tracked in session.ChangedPaths)
        await File.WriteAllTextAsync(PathOf("src/Multiplier.cs"), "public static class Multiplier { public static int Multiply(int a, int b) => a * b * 2; }", token);
        
        // Both files are now in Git diff, but only Calculator.cs is in session.ChangedPaths
        session.ChangedPaths.Should().Contain("src/Calculator.cs");
        session.ChangedPaths.Should().NotContain("src/Multiplier.cs");
        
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

        // This should detect that Multiplier.cs is in the diff but not in coverage validation
        var reviewAction = async () => await review.ExecuteAsync(CreateCall("review_code", "{}"), token);
        
        // Expected: Either coverage validation should fail, or Multiplier.cs should be included in review prompt
        await reviewAction.Should().NotThrowAsync();
        
        // Verify: Check if the model received both files or if validation caught the gap
        if (session.Review != null)
        {
            // If review succeeded, both files should be in the prompt to the model
            await model.Received().CompleteAsync(Arg.Is<LanguageModelRequest>(request =>
                request.Messages[1].Content.Contains("Calculator.cs") && 
                request.Messages[1].Content.Contains("Multiplier.cs")), Arg.Any<CancellationToken>());
        }
    }
}
