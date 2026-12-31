using System.Text.Json;
using Mtpr.TestUtilities;
using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Abstractions.Coding;
using MTPR.Agent.Core.Exceptions;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Models.Coding;
using MTPR.Agent.Core.Parsers;
using MTPR.Agent.Core.Policies;
using MTPR.Agent.Core.Tests.TestDoubles;
using MTPR.Agent.Core.Tools;

namespace MTPR.Agent.Core.Tests.Tools;

public sealed class DotnetCommandToolsTests : WorkspaceTestBase
{
    private const string passedOneTest = "Passed! - Failed: 0, Passed: 1, Skipped: 0, Total: 1";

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
    public async Task Build_Should_GiveTheMessagesOfTheCompiler_TheErrorsFirst()
    {
        var output = string.Join('\n', Enumerable.Range(1, 40).SelectMany(i => (string[])[$"A.cs({i},1): warning CS0168: w{i}", $"B.cs({i},2): error CS1002: e{i}"]));

        var actual = await executeBuild(new StubCommandRunner(1, output), approved: true, "{}");

        // The list is cut when it is long, and an error that is missing from it would matter more than a warning.
        actual.Diagnostics.Should().HaveCount(50);
        actual.Diagnostics.Take(40).Should().OnlyContain(diagnostic => diagnostic.IsError);
        actual.Diagnostics[0].Should().Be(new BuildDiagnostic("B.cs", 1, 2, "error", "CS1002", "e1"));
        actual.Diagnostics[40].Should().Be(new BuildDiagnostic("A.cs", 1, 1, "warning", "CS0168", "w1"));
        actual.Tests.Should().BeNull();
    }

    [Fact]
    public async Task Build_Should_GiveNoMessages_When_TheUserRefusedIt()
    {
        var actual = await executeBuild(new StubCommandRunner(1, "A.cs(1,1): error CS1002: e"), approved: false, "{}");

        actual.Diagnostics.Should().BeEmpty();
    }

    [Fact]
    public async Task Tests_Should_GiveTheSumOfWhatEveryTestProjectReports()
    {
        const string output = """
            A.cs(1,1): warning CS0168: unused
              Failed Orders.Tests.Total_Should_Add [12 ms]
              Error Message:
               Expected 3, found 2.
              Stack Trace:
               at Orders.Tests.Total_Should_Add()
            Failed! - Failed: 1, Passed: 2, Skipped: 1, Total: 4
            Passed! - Failed: 0, Passed: 5, Skipped: 0, Total: 5
            """;

        var actual = await executeTests(new StubCommandRunner(1, output), "{}");

        actual.Tests.Should().BeEquivalentTo(new TestSummary(8, 1, 1, [new("Orders.Tests.Total_Should_Add", "Expected 3, found 2.")]));
        actual.Diagnostics.Should().ContainSingle().Which.Severity.Should().Be("warning");
    }

    [Fact]
    public async Task Tests_Should_CutALongListOfFailures_AndKeepTheirNumber()
    {
        var output = string.Join('\n', Enumerable.Range(1, 40).Select(i => $"  Failed T{i} [1 ms]\n  Error Message:\n   m{i}")) + "\nFailed! - Failed: 40, Passed: 0, Skipped: 0, Total: 40";

        var actual = await executeTests(new StubCommandRunner(1, output), "{}");

        actual.Tests!.Failed.Should().Be(40);
        actual.Tests.Failures.Should().HaveCount(30);
    }

    [Fact]
    public async Task Tests_Should_GiveNoSummary_When_NoTestRan()
    {
        var actual = await executeTests(new StubCommandRunner(1, "A.cs(1,1): error CS1002: ; expected"), "{}");

        actual.Tests.Should().BeNull();
        actual.Diagnostics.Should().ContainSingle();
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
                WriteCoverageResult(outputDirectory, "first", "<coverage />");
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

    [Fact]
    public async Task Tests_Should_NotSubstituteAnUnrelatedReportForAMissingAttachment()
    {
        var collector = Substitute.For<IReviewChangeInputCollector>();
        collector.CollectAsync(Root, Arg.Any<CancellationToken>()).Returns(new ReviewChangeInput("", "", []));
        var runner = Substitute.For<ICommandRunner>();
        string? outputDirectory = null;
        runner.RunAsync("dotnet", Arg.Any<IReadOnlyList<string>>(), Root, Arg.Any<CancellationToken>()).Returns(call =>
        {
            var args = call.ArgAt<IReadOnlyList<string>>(1);
            outputDirectory = args[args.ToList().IndexOf("--results-directory") + 1];
            Directory.CreateDirectory(outputDirectory);
            WriteCoverageResult(outputDirectory, "first", "<coverage />");
            WriteCoverageResult(outputDirectory, "second", null);
            Directory.CreateDirectory(Path.Combine(outputDirectory, "unrelated"));
            File.WriteAllText(Path.Combine(outputDirectory, "unrelated", "coverage.cobertura.xml"), "<coverage />");
            const string output = "Passed! - Failed: 0, Passed: 1, Skipped: 0, Total: 1";
            return Task.FromResult(new CommandResult(0, $"{output}\n{output}"));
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

    [Theory]
    [InlineData("complete")]
    [InlineData("numbered-attachment")]
    [InlineData("empty-run")]
    [InlineData("malformed-result")]
    [InlineData("invalid-count")]
    [InlineData("missing-collector")]
    [InlineData("missing-settings")]
    [InlineData("missing-deployment")]
    [InlineData("multiple-attachments")]
    [InlineData("duplicate-attachment")]
    [InlineData("outside-directory")]
    [InlineData("oversized-attachment")]
    [InlineData("missing-run")]
    public async Task Tests_Should_RequireAnAttachmentForEveryExecutedRun(string scenario)
    {
        var collector = Substitute.For<IReviewChangeInputCollector>();
        collector.CollectAsync(Root, Arg.Any<CancellationToken>()).Returns(new ReviewChangeInput("", "", []));
        var runner = Substitute.For<ICommandRunner>();
        string? outputDirectory = null;
        runner.RunAsync("dotnet", Arg.Any<IReadOnlyList<string>>(), Root, Arg.Any<CancellationToken>()).Returns(call =>
        {
            var args = call.ArgAt<IReadOnlyList<string>>(1);
            outputDirectory = args[args.ToList().IndexOf("--results-directory") + 1];
            Directory.CreateDirectory(outputDirectory);
            WriteCoverageResult(outputDirectory, "first", "<coverage />");
            WriteCoverageResult(outputDirectory, "second", "<coverage />");
            var resultPath = Path.Combine(outputDirectory, "second.trx");
            var xml = File.ReadAllText(resultPath);
            if (scenario == "numbered-attachment")
            {
                var attachmentDirectory = Path.Combine(outputDirectory, "second", "In", "machine");
                File.Move(Path.Combine(attachmentDirectory, "coverage.cobertura.xml"), Path.Combine(attachmentDirectory, "coverage.cobertura[1].xml"));
                xml = xml.Replace("coverage.cobertura.xml", "coverage.cobertura[1].xml");
            }
            xml = scenario switch
            {
                "empty-run" => xml.Replace("total=\"1\"", "total=\"0\""),
                "malformed-result" => "<invalid",
                "invalid-count" => xml.Replace("notExecuted=\"0\"", "notExecuted=\"2\""),
                "missing-collector" => xml.Replace("datacollector://microsoft/CoverletCodeCoverage/1.0", "other"),
                "missing-settings" => xml.Replace("<TestSettings><Deployment runDeploymentRoot=\"second\" /></TestSettings>", ""),
                "missing-deployment" => xml.Replace("<Deployment runDeploymentRoot=\"second\" />", ""),
                "multiple-attachments" => xml.Replace("</UriAttachments>", "<UriAttachment><A href=\"other/coverage.cobertura.xml\" /></UriAttachment></UriAttachments>"),
                "duplicate-attachment" => xml.Replace("runDeploymentRoot=\"second\"", "runDeploymentRoot=\"first\""),
                "outside-directory" => xml.Replace("runDeploymentRoot=\"second\"", "runDeploymentRoot=\"../../../outside\""),
                _ => xml
            };
            File.WriteAllText(resultPath, xml);
            if (scenario == "oversized-attachment")
            {
                using var stream = File.OpenWrite(Path.Combine(outputDirectory, "second", "In", "machine", "coverage.cobertura.xml"));
                stream.SetLength(16 * 1024 * 1024 + 1);
            }

            if (scenario == "missing-run")
            {
                File.Delete(resultPath);
            }

            const string output = "Passed! - Failed: 0, Passed: 1, Skipped: 0, Total: 1";
            return Task.FromResult(new CommandResult(0, $"{output}\n{output}"));
        });
        var tool = new RunTestsTool(PathPolicy, runner, new StubApprovalService(true), Root, session,
            new TestFailureParser(), new BuildDiagnosticParser(), collector);
        try
        {
            var result = await tool.ExecuteAsync(CreateCall("run_tests", "{}"), TestContext.Current.CancellationToken);
            result.Status.Should().Be(ToolStatus.Succeeded);
            if (scenario is "complete" or "numbered-attachment")
            {
                session.TestCoverage!.Reports.Should().HaveCount(2);
            }
            else
            {
                session.TestCoverage.Should().BeNull();
            }
        }
        finally
        {
            if (outputDirectory is not null && Directory.Exists(outputDirectory))
            {
                Directory.Delete(outputDirectory, true);
            }
        }
    }

    internal static void WriteCoverageResult(string directory, string name, string? coverage)
    {
        var attachmentDirectory = Path.Combine(directory, name, "In", "machine");
        Directory.CreateDirectory(attachmentDirectory);
        if (coverage is not null)
        {
            File.WriteAllText(Path.Combine(attachmentDirectory, "coverage.cobertura.xml"), coverage);
        }

        File.WriteAllText(Path.Combine(directory, $"{name}.trx"),
            $"<TestRun xmlns=\"http://microsoft.com/schemas/VisualStudio/TeamTest/2010\"><TestSettings><Deployment runDeploymentRoot=\"{name}\" /></TestSettings><ResultSummary><Counters total=\"1\" notExecuted=\"0\" /><CollectorDataEntries><Collector uri=\"datacollector://microsoft/CoverletCodeCoverage/1.0\"><UriAttachments><UriAttachment><A href=\"machine/coverage.cobertura.xml\" /></UriAttachment></UriAttachments></Collector></CollectorDataEntries></ResultSummary></TestRun>");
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

    [Theory]
    [InlineData("./tests/Shop.Tests/Shop.Tests.csproj", "tests/Shop.Tests/Shop.Tests.csproj")]
    [InlineData("tests//Shop.Tests/Shop.Tests.csproj", @"tests\Shop.Tests\Shop.Tests.csproj")]
    [InlineData("tests/Other/../Shop.Tests/Shop.Tests.csproj", @".\tests\Shop.Tests//Shop.Tests.csproj")]
    public async Task BuildAndTest_Should_RecordTheSameTarget_WhenTheirPathsResolveToTheSameFile(string built, string tested)
    {
        const string project = "tests/Shop.Tests/Shop.Tests.csproj";
        createProject(project);
        var build = new StubCommandRunner();
        var tests = new StubCommandRunner(0, passedOneTest);

        await executeBuild(build, approved: true, targeting(built));
        await executeTests(tests, targeting(tested));

        // The commands got one path, and the session knows the target by one text.
        build.Arguments.Should().Equal("build", "--nologo", Path.GetFullPath(PathOf(project)));
        tests.Arguments.Should().Equal("test", "--nologo", Path.GetFullPath(PathOf(project)));
        session.BuildTarget.Should().Be(project);
        session.TestTarget.Should().Be(project);
        session.TestRuns.Should().ContainSingle().Which.Target.Should().Be(project);
    }

    [Fact]
    public async Task BuildAndTest_Should_RecordTheTarget_AsTheFileSystemKeepsItsName()
    {
        const string otherCase = "TESTS/shop.tests/Shop.Tests.csproj";
        createProject("tests/Shop.Tests/Shop.Tests.csproj");

        await executeBuild(new StubCommandRunner(), approved: true, targeting(otherCase));

        // Where the file system finds the file by both paths, it has one name. Where it does not, the other path names a file that is not there.
        session.BuildTarget.Should().Be(File.Exists(PathOf(otherCase)) ? "tests/Shop.Tests/Shop.Tests.csproj" : otherCase);
    }

    [Fact]
    public async Task BuildAndTest_Should_RecordTwoTargets_WhenOnlyTheCaseOfTheirPathsDiffers()
    {
        var workspace = PathOf("workspace");
        await TestDirectory.CreateCaseSensitiveAsync(workspace, TestContext.Current.CancellationToken);
        createProject("workspace/tests/App.Tests.csproj");
        createProject("workspace/TESTS/App.Tests.csproj");
        var policy = new WorkspacePathPolicy(workspace);
        var approval = new StubApprovalService(approved: true);
        var build = new StubCommandRunner();
        var tests = new StubCommandRunner(0, passedOneTest);

        await new BuildProjectTool(policy, build, approval, workspace, session, new BuildDiagnosticParser())
            .ExecuteAsync(CreateCall("build_project", targeting("tests/App.Tests.csproj")), TestContext.Current.CancellationToken);
        await new RunTestsTool(policy, tests, approval, workspace, session, new TestFailureParser(), new BuildDiagnosticParser())
            .ExecuteAsync(CreateCall("run_tests", targeting("TESTS/App.Tests.csproj")), TestContext.Current.CancellationToken);

        build.Arguments[^1].Should().Be(Path.Combine(workspace, "tests", "App.Tests.csproj"));
        tests.Arguments[^1].Should().Be(Path.Combine(workspace, "TESTS", "App.Tests.csproj"));
        session.BuildTarget.Should().Be("tests/App.Tests.csproj");
        session.TestTarget.Should().Be("TESTS/App.Tests.csproj");
    }

    [Fact]
    public async Task Build_Should_RecordTheTarget_ThatWasThereBeforeTheCommand()
    {
        createProject("src/App/App.csproj");
        var runner = Substitute.For<ICommandRunner>();
        runner.RunAsync("dotnet", Arg.Any<IReadOnlyList<string>>(), Root, Arg.Any<CancellationToken>()).Returns(_ =>
        {
            Directory.Delete(PathOf("src"), recursive: true);

            return Task.FromResult(new CommandResult(0, string.Empty));
        });
        var tool = new BuildProjectTool(PathPolicy, runner, new StubApprovalService(approved: true), Root, session, new BuildDiagnosticParser());
        const string otherCase = "SRC/app/App.csproj";
        var isFound = File.Exists(PathOf(otherCase));

        await tool.ExecuteAsync(CreateCall("build_project", targeting(otherCase)), TestContext.Current.CancellationToken);

        // What the command built is the file that its path led to when it started, also when nothing has that path afterwards.
        session.BuildTarget.Should().Be(isFound ? "src/App/App.csproj" : otherCase);
    }

    [Theory]
    [InlineData("../outside/App.csproj")]
    [InlineData(@"..\outside\App.csproj")]
    [InlineData(@"src\..\..\outside\App.csproj")]
    public async Task Build_Should_RefuseATargetOutsideOfTheWorkspace_HoweverItIsWritten(string target)
    {
        var runner = new StubCommandRunner();

        // MSBuild takes a backslash in the path of a project for a separator on every system, so the path policy has to see one as well.
        var act = () => executeBuild(runner, approved: true, targeting(target));

        await act.Should().ThrowAsync<PolicyViolationException>().WithMessage("*is outside the workspace.");
        runner.RunCount.Should().Be(0);
        session.Build.Should().Be(VerificationState.NotRun);
    }

    private static string targeting(string target) => JsonSerializer.Serialize(new { target });

    private void createProject(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(PathOf(path))!);
        File.WriteAllText(PathOf(path), "<Project />");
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
