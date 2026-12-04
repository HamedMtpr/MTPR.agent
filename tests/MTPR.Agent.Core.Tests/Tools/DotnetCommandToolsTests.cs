using Mtpr.TestUtilities;
using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Abstractions.Coding;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Models.Coding;
using MTPR.Agent.Core.Parsers;
using MTPR.Agent.Core.Tests.TestDoubles;
using MTPR.Agent.Core.Tools;

namespace MTPR.Agent.Core.Tests.Tools;

public sealed class DotnetCommandToolsTests : WorkspaceTestBase
{
    private readonly CodingSession session = new();

    [Fact]
    public async Task Build_Should_RecordSuccess_When_ExitCodeIsZero()
    {
        var runner = new StubCommandRunner(0, "");

        var actual = await executeBuild(runner, approved: true, "{}");

        actual.Status.Should().Be(ToolStatus.Succeeded);
        actual.Content.Should().Contain("No compilation errors.");
        runner.Arguments.Should().Equal("build", "--nologo");
        session.Build.Should().Be(VerificationState.Passed);
    }

    [Fact]
    public async Task Build_Should_ReturnOutput_When_SucceededWithOutput()
    {
        var actual = await executeBuild(new StubCommandRunner(0, "Build ok"), approved: true, "{}");

        actual.Content.Should().Contain("Build ok");
    }

    [Fact]
    public async Task Build_Should_ListErrors_When_Failed()
    {
        var output = string.Join('\n', Enumerable.Range(1, 31).Select(i => $"A.cs({i},1): error CS1002: e{i}"));

        var actual = await executeBuild(new StubCommandRunner(1, output), approved: true, """{"target":"App.csproj"}""");

        actual.Status.Should().Be(ToolStatus.Failed);
        actual.Content.Should().Contain("31 compilation error(s):").And.Contain("e30").And.NotContain("e31");
        session.Build.Should().Be(VerificationState.Failed);
    }

    [Fact]
    public async Task Tests_Should_NotCountSkippedTests_When_AllTestsWereSkipped()
    {
        var output = "Passed! - Failed: 0, Passed: 0, Skipped: 2, Total: 2";

        var actual = await executeTests(new StubCommandRunner(0, output), "{}");

        actual.Status.Should().Be(ToolStatus.Failed);
        session.TestCount.Should().Be(0);
    }

    [Fact]
    public async Task Build_Should_PassResolvedTarget_When_TargetIsGiven()
    {
        var runner = new StubCommandRunner();

        await executeBuild(runner, approved: true, """{"target":"App.csproj"}""");

        runner.Arguments.Should().Equal("build", "--nologo", PathOf("App.csproj"));
    }

    [Fact]
    public async Task Build_Should_NotRun_When_Denied()
    {
        var runner = new StubCommandRunner();

        var actual = await executeBuild(runner, approved: false, "{}");

        actual.Status.Should().Be(ToolStatus.Denied);
        runner.RunCount.Should().Be(0);
        session.Build.Should().Be(VerificationState.NotRun);
    }

    [Fact]
    public async Task Tests_Should_RecordSuccess_When_ExitCodeIsZero()
    {
        var actual = await executeTests(new StubCommandRunner(0, "Passed! - Failed: 0, Passed: 1, Skipped: 0, Total: 1"), "{}");

        actual.Status.Should().Be(ToolStatus.Succeeded);
        actual.Content.Should().Contain("Passed!");
        session.Tests.Should().Be(VerificationState.Passed);
        session.TestCount.Should().Be(1);
    }

    [Fact]
    public async Task Tests_Should_BindReportsToTheExecutedChanges()
    {
        var changes = new ReviewChangeInput("staged", "working", []);
        var collector = Substitute.For<IReviewChangeInputCollector>();
        collector.CollectAsync(Root, Arg.Any<CancellationToken>()).Returns(changes);
        var runner = Substitute.For<ICommandRunner>();
        string? outputDirectory = null;
        runner.RunAsync("dotnet", Arg.Any<IReadOnlyList<string>>(), Root, Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                var args = call.ArgAt<IReadOnlyList<string>>(1);
                outputDirectory = args[args.ToList().IndexOf("--results-directory") + 1];
                Directory.CreateDirectory(outputDirectory);
                File.WriteAllText(Path.Combine(outputDirectory, "coverage.cobertura.xml"), "<coverage />");
                return Task.FromResult(new CommandResult(0, "Passed! - Failed: 0, Passed: 1, Skipped: 0, Total: 1"));
            });
        var tool = new RunTestsTool(PathPolicy, runner, new StubApprovalService(true), Root, session,
            new TestFailureParser(), new BuildDiagnosticParser(), collector);

        try
        {
            var result = await tool.ExecuteAsync(CreateCall("run_tests", "{}"), TestContext.Current.CancellationToken);

            result.Status.Should().Be(ToolStatus.Succeeded);
            session.TestCoverage.Should().NotBeNull();
            session.TestCoverage!.Changes.Should().Be(changes);
            session.TestCoverage.Reports.Should().ContainSingle().Which.Should().Be("<coverage />");
        }
        finally
        {
            if (outputDirectory is not null && Directory.Exists(outputDirectory))
            {
                Directory.Delete(outputDirectory, true);
            }
        }
    }

    [Theory]
    [InlineData("before-error")]
    [InlineData("after-error")]
    [InlineData("missing-results")]
    [InlineData("partial-results")]
    [InlineData("oversized")]
    [InlineData("staged")]
    [InlineData("working")]
    [InlineData("committed")]
    [InlineData("untracked")]
    public async Task Tests_Should_RejectUnreliableCoverage(string scenario)
    {
        var changes = new ReviewChangeInput("", "", []);
        var altered = scenario switch
        {
            "staged" => changes with { StagedDiff = "change" },
            "working" => changes with { WorkingTreeDiff = "change" },
            "committed" => changes with { CommittedDiff = "change" },
            "untracked" => changes with { UntrackedFiles = [new UntrackedReviewFile("new", "YQ==")] },
            _ => changes
        };
        var calls = 0;
        var collector = Substitute.For<IReviewChangeInputCollector>();
        collector.CollectAsync(Root, Arg.Any<CancellationToken>()).Returns(_ =>
        {
            calls++;
            if ((scenario == "before-error" && calls == 1) || (scenario == "after-error" && calls == 2))
            {
                return Task.FromException<ReviewChangeInput>(new InvalidOperationException("unavailable"));
            }

            return Task.FromResult(calls == 1 ? changes : altered);
        });
        var runner = Substitute.For<ICommandRunner>();
        string? outputDirectory = null;
        runner.RunAsync("dotnet", Arg.Any<IReadOnlyList<string>>(), Root, Arg.Any<CancellationToken>()).Returns(call =>
        {
            var args = call.ArgAt<IReadOnlyList<string>>(1);
            outputDirectory = args[args.ToList().IndexOf("--results-directory") + 1];
            if (scenario != "missing-results")
            {
                Directory.CreateDirectory(outputDirectory);
                using var stream = File.Create(Path.Combine(outputDirectory, "coverage.cobertura.xml"));
                stream.SetLength(scenario == "oversized" ? 16 * 1024 * 1024 + 1 : 1);
            }

            var output = "Passed! - Failed: 0, Passed: 1, Skipped: 0, Total: 1";
            return Task.FromResult(new CommandResult(0, scenario == "partial-results" ? $"{output}\n{output}" : output));
        });
        var tool = new RunTestsTool(PathPolicy, runner, new StubApprovalService(true), Root, session,
            new TestFailureParser(), new BuildDiagnosticParser(), collector);

        try
        {
            var result = await tool.ExecuteAsync(CreateCall("run_tests", "{}"), TestContext.Current.CancellationToken);

            result.Status.Should().Be(ToolStatus.Succeeded);
            session.TestCoverage.Should().BeNull();
        }
        finally
        {
            if (outputDirectory is not null && Directory.Exists(outputDirectory))
            {
                Directory.Delete(outputDirectory, true);
            }
        }
    }

    [Fact]
    public async Task Tests_Should_ListFailuresAndCompileErrors_When_Failed()
    {
        var failures = Substitute.For<ITestFailureParser>();
        failures.Parse(Arg.Any<string>()).Returns([.. Enumerable.Range(1, 31).Select(i => new TestFailure($"T{i}", $"m{i}"))]);
        var errors = string.Join('\n', Enumerable.Range(1, 31).Select(i => $"A.cs({i},1): error CS1002: e{i}"));
        var tool = new RunTestsTool(
            PathPolicy,
            new StubCommandRunner(1, errors),
            new StubApprovalService(approved: true),
            Root,
            session,
            failures,
            new BuildDiagnosticParser());

        var actual = await tool.ExecuteAsync(CreateCall("run_tests", "{}"), TestContext.Current.CancellationToken);

        actual.Status.Should().Be(ToolStatus.Failed);
        actual.Content.Should().Contain("The tests did not compile. 31").And.Contain("- T30: m30");
        actual.Content.Should().NotContain("e31").And.NotContain("T31");
        session.Tests.Should().Be(VerificationState.Failed);
    }

    [Fact]
    public async Task Tests_Should_ReturnRawOutput_When_NothingIsParsed()
    {
        var actual = await executeTests(new StubCommandRunner(1, "boom"), "{}");

        actual.Content.Should().Contain("boom");
    }

    [Fact]
    public async Task Tests_Should_PassResolvedTarget_When_TargetIsGiven()
    {
        var runner = new StubCommandRunner();

        await executeTests(runner, """{"target":"T.csproj"}""");

        runner.Arguments.Should().Equal("test", "--nologo", PathOf("T.csproj"));
    }

    [Fact]
    public async Task Tests_Should_Fail_When_NoTestWasExecuted()
    {
        var actual = await executeTests(new StubCommandRunner(0, "Build succeeded."), "{}");

        actual.Status.Should().Be(ToolStatus.Failed);
        actual.Content.Should().Contain("No tests were executed.");
        session.Tests.Should().Be(VerificationState.Failed);
    }

    [Theory]
    [InlineData("build_project")]
    [InlineData("run_tests")]
    public async Task Execute_Should_RejectTarget_When_NotASolutionOrProject(string name)
    {
        var runner = new StubCommandRunner();
        var json = JsonTestData.Parse("""{"target":"evil.sh"}""");
        ITool tool = name == "build_project"
            ? new BuildProjectTool(PathPolicy, runner, new StubApprovalService(true), Root, session, new BuildDiagnosticParser())
            : new RunTestsTool(PathPolicy, runner, new StubApprovalService(true), Root, session, new TestFailureParser(), new BuildDiagnosticParser());

        var actual = await tool.ExecuteAsync(new("call-1", name, json), TestContext.Current.CancellationToken);

        actual.Status.Should().Be(ToolStatus.Failed);
        runner.RunCount.Should().Be(0);
    }

    [Fact]
    public async Task Build_Should_RecordTarget()
    {
        await executeBuild(new StubCommandRunner(), approved: true, """{"target":"App.csproj"}""");

        session.BuildTarget.Should().Be("App.csproj");
    }

    private Task<ToolResult> executeBuild(StubCommandRunner runner, bool approved, string json) =>
        new BuildProjectTool(
            PathPolicy,
            runner,
            new StubApprovalService(approved),
            Root,
            session,
            new BuildDiagnosticParser())
            .ExecuteAsync(CreateCall("build_project", json), TestContext.Current.CancellationToken);

    private Task<ToolResult> executeTests(StubCommandRunner runner, string json) =>
        new RunTestsTool(
            PathPolicy,
            runner,
            new StubApprovalService(approved: true),
            Root,
            session,
            new TestFailureParser(),
            new BuildDiagnosticParser())
            .ExecuteAsync(CreateCall("run_tests", json), TestContext.Current.CancellationToken);
}
