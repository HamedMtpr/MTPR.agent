using System.Text.RegularExpressions;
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
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Reviewers;

public partial class IndependentReviewEndToEndTests
{
    private const string libraryProject =
        """<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup></Project>""";

    private const string testTarget = """{"target":"tests/App.Tests.csproj"}""";

    private static readonly (string Name, string Content)[] declarationOnlyFiles =
    [
        ("src/IShape.cs", "public interface IShape { double Area(); string Name { get; } int this[int index] { get; } event System.EventHandler Changed; }"),
        ("src/StaticFieldInterface.cs", "public interface IStaticField { static int Total; }"),
        ("src/Color.cs", "public enum Color { Red, Green = 5 }"),
        ("src/Handler.cs", "public delegate void Handler(int value);"),
        ("src/Marker.cs", "public class Marker { }"),
        ("src/Derived.cs", "public class Derived : Marker { }"),
        ("src/Constants.cs", "public static class Constants { public const int Max = 5; public const string Name = \"x\"; }"),
        ("src/AbstractShape.cs", "public abstract class AbstractShape { public abstract double Area(); public abstract string Name { get; } public abstract event System.EventHandler Changed; protected int count; }"),
        ("src/Native.cs", "public static class Native { [System.Runtime.InteropServices.DllImport(\"libc\")] public static extern int getpid(); }"),
        ("src/PlainStruct.cs", "public struct PlainStruct { public int X; public int Y; }"),
        ("src/FieldOnly.cs", "public class FieldOnly { public int Value; protected string? Name; }"),
        ("src/FieldLikeEvent.cs", "public class FieldLikeEvent { public event System.EventHandler? Changed; }"),
        ("src/PartialDeclaration.cs", "public partial class PartialDeclaration { partial void OnChanged(); }"),
        ("src/EmptyRecord.cs", "public record EmptyRecord;"),
        ("src/RecordStruct.cs", "public record struct EmptyRecordStruct;"),
        ("src/NestedDeclarations.cs", "public static class Outer { public enum Kind { A } public interface IInner { void M(); } public delegate int Callback(); }"),
        ("src/GlobalUsings.cs", "global using System.Text;"),
        ("src/AssemblyInfo.cs", "[assembly: System.Runtime.CompilerServices.InternalsVisibleTo(\"App.Tests\")]")
    ];

    [Fact]
    [Trait("Category", "RealDotnet")]
    public async Task RealChangeMissingFromCoverage_BlocksIndependentReviewAndCompletion()
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        timeout.CancelAfter(TestTimeLimits.RealDotnet);
        var token = timeout.Token;
        var commands = new ProcessCommandRunner();
        await createCoveredBaselineAsync(commands, token);

        // The change is made outside the agent tools and staged, so only Git reveals it. The tested target
        // does not reference its project, so the real coverage report of the test run cannot contain it.
        Directory.CreateDirectory(PathOf("extras"));
        await File.WriteAllTextAsync(PathOf("extras/Extras.csproj"), libraryProject, token);
        await File.WriteAllTextAsync(PathOf("extras/Multiplier.cs"), "public static class Multiplier { public static int Multiply(int a, int b) => a * b; }", token);
        await stageAsync(commands, "extras", token);
        var workflow = createWorkflow(commands, "Add Multiplier.Multiply and verify it with tests.");

        await buildAndTestAsync(workflow, token);
        workflow.Session.TestCoverage!.Reports.Should().ContainSingle().Which.Should().Contain("Calculator.cs").And.NotContain("Multiplier.cs");
        await assertCompletionBlockedAsync(workflow, "Coverage is missing for one or more changed production files.", token);

        // Covering the same file with a real test supplies its coverage, and only then is completion accepted.
        await File.WriteAllTextAsync(PathOf("tests/App.Tests.csproj"), createTestProject("../src/App.csproj", "../extras/Extras.csproj"), token);
        await File.WriteAllTextAsync(PathOf("tests/MultiplierTests.cs"), "public class MultiplierTests { [Xunit.Fact] public void Multiplies() => Xunit.Assert.Equal(6, Multiplier.Multiply(2, 3)); }", token);
        await buildAndTestAsync(workflow, token);
        await assertCompletionAcceptedAsync(workflow, "Add Multiplier.Multiply", "Multiplier.cs", token);
    }

    [Fact]
    [Trait("Category", "RealDotnet")]
    public async Task RealChangeNotExecutedByTests_BlocksIndependentReviewAndCompletion()
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        timeout.CancelAfter(TestTimeLimits.RealDotnet);
        var token = timeout.Token;
        var commands = new ProcessCommandRunner();
        await createCoveredBaselineAsync(commands, token);

        // The change is made outside the agent tools and staged, so only Git reveals it. It is compiled into
        // the tested assembly, so the real coverage report lists it, but no test executes any of its lines.
        await File.WriteAllTextAsync(PathOf("src/Subtractor.cs"), "public static class Subtractor { public static int Subtract(int a, int b) => a - b; }", token);
        await stageAsync(commands, "src/Subtractor.cs", token);
        var workflow = createWorkflow(commands, "Add Subtractor.Subtract and verify it with tests.");

        await buildAndTestAsync(workflow, token);
        workflow.Session.TestCoverage!.Reports.Should().ContainSingle().Which.Should().Contain("Calculator.cs").And.Contain("Subtractor.cs");
        await assertCompletionBlockedAsync(
            workflow,
            "The tests did not execute any line of the changed production files: src/Subtractor.cs. Add tests that execute them.",
            token);

        // A real test that executes the same file removes the block.
        await File.WriteAllTextAsync(PathOf("tests/SubtractorTests.cs"), "public class SubtractorTests { [Xunit.Fact] public void Subtracts() => Xunit.Assert.Equal(1, Subtractor.Subtract(3, 2)); }", token);
        await buildAndTestAsync(workflow, token);
        await assertCompletionAcceptedAsync(workflow, "Add Subtractor.Subtract", "Subtractor.cs", token);
    }

    [Fact]
    [Trait("Category", "RealDotnet")]
    public async Task RealChangeWithoutExecutableCode_PassesIndependentReviewAndCompletion()
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        timeout.CancelAfter(TestTimeLimits.RealDotnet);
        var token = timeout.Token;
        var commands = new ProcessCommandRunner();
        await createCoveredBaselineAsync(commands, token);

        // The files are changed outside the agent tools, staged and compiled into the tested assembly. None of them
        // declares executable code, so the real coverage report cannot list them and no test could change that.
        foreach (var (name, content) in declarationOnlyFiles)
        {
            ExecutableCode.IsDeclaredIn(content).Should().BeFalse(name);
            await File.WriteAllTextAsync(PathOf(name), content, token);
        }

        await stageAsync(commands, "src", token);
        var workflow = createWorkflow(commands, "Declare the shape contracts.");

        await buildAndTestAsync(workflow, token);
        var report = workflow.Session.TestCoverage!.Reports.Should().ContainSingle().Which;
        report.Should().Contain("Calculator.cs");
        foreach (var (name, _) in declarationOnlyFiles)
        {
            report.Should().NotContain(Path.GetFileName(name));
        }

        // Coverage is not required for these files, so the review completes and names them to the independent reviewer.
        await assertCompletionAcceptedAsync(workflow, "Declare the shape contracts", "IShape.cs", token);
        workflow.ModelRequests.Should().ContainSingle().Which.Messages[1].Content.Should()
            .MatchRegex(@"changedFilesWithoutExecutableCode.*AbstractShape\.cs.*StaticFieldInterface\.cs");
    }

    private static string createTestProject(params string[] references) =>
        """<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net10.0</TargetFramework><IsTestProject>true</IsTestProject></PropertyGroup><ItemGroup>"""
        + """<PackageReference Include="Microsoft.NET.Test.Sdk" Version="18.12.0" /><PackageReference Include="xunit.v3" Version="3.2.2" />"""
        + """<PackageReference Include="xunit.runner.visualstudio" Version="3.1.4" /><PackageReference Include="coverlet.collector" Version="10.1.1" />"""
        + string.Concat(references.Select(reference => $"""<ProjectReference Include="{reference}" />"""))
        + "</ItemGroup></Project>";

    private static async Task buildAndTestAsync(ReviewWorkflow workflow, CancellationToken token)
    {
        var built = await workflow.Build.ExecuteAsync(CreateCall("build_project", testTarget), token);
        built.Status.Should().Be(ToolStatus.Succeeded, built.Content);
        var tested = await workflow.Tests.ExecuteAsync(CreateCall("run_tests", testTarget), token);
        tested.Status.Should().Be(ToolStatus.Succeeded, tested.Content);
        workflow.Session.TestCoverage.Should().NotBeNull();
    }

    private static async Task assertCompletionBlockedAsync(ReviewWorkflow workflow, string coverageReason, CancellationToken token)
    {
        // The build and the tests pass and no tool recorded a change, so the coverage reason is the only one that blocks completion.
        workflow.Session.ChangedPaths.Should().BeEmpty();
        (await workflow.Review.ExecuteAsync(CreateCall("review_code", "{}"), token)).Status.Should().Be(ToolStatus.Succeeded);
        workflow.Session.Review!.IncompleteReasons.Should().Contain($"Current-run coverage is unavailable: {coverageReason}");
        var blocked = await workflow.Completion.ExecuteAsync(CreateCall("complete_task", "{}"), token);
        blocked.Status.Should().Be(ToolStatus.Failed);
        blocked.Content.Should().StartWith("The code review is incomplete:").And.Contain(coverageReason).And.NotContain(Environment.NewLine);
        workflow.ModelRequests.Should().BeEmpty();
    }

    private static async Task assertCompletionAcceptedAsync(ReviewWorkflow workflow, string requirement, string fileInEvidence, CancellationToken token)
    {
        (await workflow.Review.ExecuteAsync(CreateCall("review_code", "{}"), token)).Status.Should().Be(ToolStatus.Succeeded);
        workflow.Session.Review!.IncompleteReasons.Should().BeEmpty();
        var accepted = await workflow.Completion.ExecuteAsync(CreateCall("complete_task", "{}"), token);
        accepted.Status.Should().Be(ToolStatus.Succeeded, accepted.Content);
        workflow.ModelRequests.Should().ContainSingle().Which.Messages[1].Content.Should()
            .Contain(requirement).And.MatchRegex($"Current-run coverage.*{Regex.Escape(fileInEvidence)}");
    }

    private ReviewWorkflow createWorkflow(ProcessCommandRunner commands, string requirements)
    {
        var session = new CodingSession();
        session.SetTaskRequirements(requirements);
        var approval = new StubApprovalService(true);
        var collector = new ReviewChangeInputCollector(commands, session);
        var modelRequests = new List<LanguageModelRequest>();
        var model = Substitute.For<ILanguageModel>();
        model.CompleteAsync(Arg.Do<LanguageModelRequest>(modelRequests.Add), Arg.Any<CancellationToken>())
            .Returns(new LanguageModelResponse("""{"complete":true,"issues":[]}""", FinishReason.Stop, null));
        var git = Substitute.For<IGitAnalyzer>();
        git.AnalyzeAsync(Root, Arg.Any<CancellationToken>()).Returns(GitInfo.NotRepository);
        var reviewer = new CodeReviewer(git, Substitute.For<IGitDiffAnalyzer>(), Substitute.For<ICodeQualityAnalyzer>(),
            Substitute.For<ICoverageAnalyzer>(), changeInputCollector: collector,
            substantiveReviewer: new SubstantiveReviewer(model, new AgentOptions("model")));

        return new(
            session,
            new BuildProjectTool(PathPolicy, commands, approval, Root, session, new BuildDiagnosticParser()),
            new RunTestsTool(PathPolicy, commands, approval, Root, session, new TestFailureParser(), new BuildDiagnosticParser(), collector),
            new ReviewCodeTool(session, reviewer, Root),
            new CompleteTaskTool(session, new VerifiedChangesCompletionCriteria(Root, new SolutionParser(), new ProjectParser(), reviewInputCollector: collector)),
            modelRequests);
    }

    private async Task stageAsync(ProcessCommandRunner commands, string path, CancellationToken token)
    {
        var staged = await commands.RunAsync("git", ["add", path], Root, token);
        staged.ExitCode.Should().Be(0, staged.Output);
    }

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

    private sealed record ReviewWorkflow(
        CodingSession Session,
        BuildProjectTool Build,
        RunTestsTool Tests,
        ReviewCodeTool Review,
        CompleteTaskTool Completion,
        List<LanguageModelRequest> ModelRequests);
}
