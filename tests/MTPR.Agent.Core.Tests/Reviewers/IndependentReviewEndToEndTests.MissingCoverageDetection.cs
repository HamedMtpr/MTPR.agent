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
        await File.WriteAllTextAsync(PathOf("src/Calculator.cs"), "public static class Calculator { public static int Add(int a, int b) => a + b; public static int Subtract(int a, int b) => a - b; }", token);
        await File.WriteAllTextAsync(PathOf("src/Multiplier.cs"), "public static class Multiplier { public static int Multiply(int a, int b) => a * b; public static int Divide(int a, int b) => a / b; }", token);
        await File.WriteAllTextAsync(PathOf("tests/App.Tests.csproj"), """
            <Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net10.0</TargetFramework><IsTestProject>true</IsTestProject></PropertyGroup>
            <ItemGroup><PackageReference Include="Microsoft.NET.Test.Sdk" Version="18.12.0" /><PackageReference Include="xunit.v3" Version="3.2.2" />
            <PackageReference Include="xunit.runner.visualstudio" Version="3.1.4" /><PackageReference Include="coverlet.collector" Version="10.1.1" />
            <ProjectReference Include="../src/App.csproj" /></ItemGroup></Project>
            """, token);
        await File.WriteAllTextAsync(PathOf("tests/Tests.cs"), "public class Tests { [Xunit.Fact] public void Adds() => Xunit.Assert.Equal(3, Calculator.Add(1, 2)); [Xunit.Fact] public void Subtracts() => Xunit.Assert.Equal(1, Calculator.Subtract(3, 2)); [Xunit.Fact] public void Multiplies() => Xunit.Assert.Equal(6, Multiplier.Multiply(2, 3)); [Xunit.Fact] public void Divides() => Xunit.Assert.Equal(2, Multiplier.Divide(6, 3)); }", token);
        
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
        
        // Change Calculator.cs through tools (tracked in session.ChangedPaths) - add a comment
        var write = new ChangeTrackingTool(new WriteFileTool(PathPolicy, approval), session, Root, commands);
        var calculatorContent = "{\"path\":\"src/Calculator.cs\",\"content\":\"// Updated\\npublic static class Calculator { public static int Add(int a, int b) => a + b; public static int Subtract(int a, int b) => a - b; }\"}";
        var writeResult = await write.ExecuteAsync(CreateCall("write_file", calculatorContent), token);
        writeResult.Status.Should().Be(ToolStatus.Succeeded);
        
        // Change Multiplier.cs directly (NOT tracked in session.ChangedPaths) - add a comment
        await File.WriteAllTextAsync(PathOf("src/Multiplier.cs"), "// Updated\npublic static class Multiplier { public static int Multiply(int a, int b) => a * b; public static int Divide(int a, int b) => a / b; }", token);
        
        // Both files are now in Git diff, but only Calculator.cs is in session.ChangedPaths
        session.ChangedPaths.Should().Contain("src/Calculator.cs");
        session.ChangedPaths.Should().NotContain("src/Multiplier.cs");
        
        var collector = new ReviewChangeInputCollector(commands, session);
        var build = new BuildProjectTool(PathPolicy, commands, approval, Root, session, new BuildDiagnosticParser());
        var tests = new RunTestsTool(PathPolicy, commands, approval, Root, session, new TestFailureParser(), new BuildDiagnosticParser(), collector);
        var buildResult = await build.ExecuteAsync(CreateCall("build_project", target), token);
        buildResult.Status.Should().Be(ToolStatus.Succeeded, buildResult.Content);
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
            substantiveReviewer: new SubstantiveReviewer(model, new AgentOptions("test-model")));
        var review = new ReviewCodeTool(session, reviewer, Root);

        // Execute review - this should expose whether Multiplier.cs coverage is validated
        var reviewResult = await review.ExecuteAsync(CreateCall("review_code", "{}"), token);
        
        // Key verification: If CurrentCoverageEvidence uses session.ChangedPaths,
        // it will NOT find Multiplier.cs and should throw "Coverage is missing for one or more changed production files."
        // If it uses Git diff correctly, both files will be validated.
        
        if (reviewResult.Status == ToolStatus.Failed)
        {
            // Expected: CurrentCoverageEvidence.Format throws because Multiplier.cs is in diff but not in ChangedPaths
            reviewResult.Content.Should().Contain("Coverage is missing", "when file is in diff but not ChangedPaths");
            return; // Test passes - gap detected as expected
        }
        
        // If review succeeded, verify that coverage evidence includes Multiplier.cs
        reviewResult.Status.Should().Be(ToolStatus.Succeeded);
        session.Review.Should().NotBeNull();
        
        // Check the independent review received verification evidence
        var receivedCalls = model.ReceivedCalls().ToList();
        receivedCalls.Should().HaveCount(1);
        var request = (LanguageModelRequest?)receivedCalls[0].GetArguments()[0];
        request.Should().NotBeNull();
        
        // The verification evidence is in the User message (Messages[1].Content)
        request!.Messages.Should().HaveCount(2, "Independent review should have System and User messages");
        request.Messages[0].Role.Should().Be(ChatRole.System);
        request.Messages[1].Role.Should().Be(ChatRole.User);
        
        var verificationContent = request.Messages[1].Content;
        verificationContent.Should().NotBeNull();
        verificationContent.Should().Contain("Current-run coverage:", "verification should include coverage evidence");
        
        // Extract the coverage JSON from verification string
        var coverageStart = verificationContent!.IndexOf("Current-run coverage: ", StringComparison.Ordinal) + "Current-run coverage: ".Length;
        var coverageJson = verificationContent.Substring(coverageStart);
        
        // Both files should appear in coverage classes (they're both changed production files)
        coverageJson.Should().Contain("Calculator.cs", "Calculator.cs was changed and should have coverage validated");
        coverageJson.Should().Contain("Multiplier.cs", "Multiplier.cs was changed (in Git diff) and should have coverage validated even if not in session.ChangedPaths");
    }
}
