using System.Text.Json;
using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Abstractions.Coding;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Models.Coding;
using MTPR.Agent.Core.Parsers;
using MTPR.Agent.Core.Tests.TestDoubles;
using MTPR.Agent.Core.Tools;

namespace MTPR.Agent.Core.Tests.Tools;

/// <summary>
/// The test runs of a task are kept as evidence, and a filtered run investigates without verifying.
/// </summary>
public sealed class RunTestsEvidenceTests : WorkspaceTestBase, IDisposable
{
    private const string passedOutput = "Passed!  - Failed:     0, Passed:     2, Skipped:     0, Total:     2";

    private const string failedOutput =
        """
          Failed Shop.OrderTests.Refunds [12 ms]
          Error Message:
           Expected 5 but found 4.
          Failed Shop.OrderTests.Ships [3 ms]
          Error Message:
           Expected true.
        Failed!  - Failed:     2, Passed:     1, Skipped:     0, Total:     3
        """;

    private readonly CodingSession session = new();
    private readonly RecordingApprovalService approval = new();
    private readonly List<IReadOnlyList<string>> commands = [];
    private Action<string> whenResultsAreWritten = _ => { };
    private string? resultsDirectory;

    public new void Dispose()
    {
        if (resultsDirectory is not null && Directory.Exists(resultsDirectory))
        {
            Directory.Delete(resultsDirectory, recursive: true);
        }

        base.Dispose();
    }

    [Fact]
    public async Task ExecuteAsync_Should_KeepARunBeforeTheFirstChangeAsBaseline()
    {
        var actual = await execute("{}", new CommandResult(0, passedOutput));

        actual.Status.Should().Be(ToolStatus.Succeeded);
        session.TestRuns.Should().BeEquivalentTo([new TestRunRecord(0, string.Empty, string.Empty, true, 2, [])]);
        session.TestRuns[0].IsBaseline.Should().BeTrue();
    }

    [Fact]
    public async Task ExecuteAsync_Should_KeepTheFailedTestsOfTheOutput_When_NoResultFilesAreWritten()
    {
        session.RecordChange("src/Order.cs");

        var actual = await execute("""{ "target": "tests/Shop.Tests.csproj" }""", new CommandResult(1, failedOutput));

        actual.Status.Should().Be(ToolStatus.Failed);
        session.TestRuns.Should().BeEquivalentTo(
        [
            new TestRunRecord(1, "tests/Shop.Tests.csproj", string.Empty, false, 3, ["Shop.OrderTests.Refunds", "Shop.OrderTests.Ships"])
        ]);
        session.TestRuns[0].IsBaseline.Should().BeFalse();
        session.PassedTests.Should().BeEmpty();
    }

    [Fact]
    public async Task ExecuteAsync_Should_KeepTheTestsOfTheResultFiles_When_TheyAreWritten()
    {
        var actual = await execute(
            "{}",
            new CommandResult(1, failedOutput),
            withResultFiles: true,
            ("Shop.OrderTests.Pays", "Passed"),
            ("Shop.OrderTests.Refunds(amount: 5)", "Failed"));

        actual.Status.Should().Be(ToolStatus.Failed);

        // The result files name a test as the test framework does, with the arguments of a theory.
        session.TestRuns.Should().ContainSingle().Which.FailedTests.Should().Equal("Shop.OrderTests.Refunds(amount: 5)");
        session.PassedTests.Should().BeEquivalentTo("Shop.OrderTests.Pays");
    }

    [Fact]
    public async Task ExecuteAsync_Should_ReplaceThePassedTests_WithThoseOfTheLatestRun()
    {
        await execute("{}", new CommandResult(0, passedOutput), withResultFiles: true, ("A", "Passed"), ("B", "Passed"));
        await execute("{}", new CommandResult(0, passedOutput), withResultFiles: true, ("B", "Passed"), ("C", "Passed"));

        session.TestRuns.Should().HaveCount(2);
        session.PassedTests.Should().BeEquivalentTo("B", "C");
    }

    [Fact]
    public async Task ExecuteAsync_Should_KeepEveryFailedTestOnce_AndAtMostTwoHundred()
    {
        var failures = Substitute.For<ITestFailureParser>();
        failures.Parse(Arg.Any<string>()).Returns([.. Enumerable.Range(0, 250).Select(index => new TestFailure($"T{index % 230}", "m"))]);
        var tool = new RunTestsTool(
            PathPolicy,
            new StubCommandRunner(1, "Failed!  - Failed: 250, Passed: 0, Skipped: 0, Total: 250"),
            approval,
            Root,
            session,
            failures,
            new BuildDiagnosticParser());

        await tool.ExecuteAsync(CreateCall("run_tests", "{}"), TestContext.Current.CancellationToken);

        session.TestRuns[0].FailedTests.Should().HaveCount(200).And.OnlyHaveUniqueItems().And.StartWith("T0").And.EndWith("T199");
    }

    [Fact]
    public async Task ExecuteAsync_Should_PassTheFilterToTheCommand_AndShowItToTheUser()
    {
        await execute("""{ "target": "tests/Shop.Tests.csproj", "filter": " FullyQualifiedName~Refunds " }""", new CommandResult(1, failedOutput));

        commands.Should().ContainSingle().Which.Should().Equal(
            "test",
            "--nologo",
            Path.GetFullPath(PathOf("tests/Shop.Tests.csproj")),
            "--filter",
            "FullyQualifiedName~Refunds");
        approval.Requests.Should().ContainSingle().Which.Details.Should().EndWith("--filter FullyQualifiedName~Refunds'.");
    }

    [Theory]
    [InlineData("""x";PreBuildEvent=echo started;Rest="y""")]
    [InlineData("""FullyQualifiedName=Shop.OrderTests.Refunds(reason: "late")""")]
    [InlineData("@options.rsp")]
    [InlineData(" @options.rsp")]
    [InlineData("-p:PreBuildEvent=calc")]
    public async Task ExecuteAsync_Should_RefuseAFilter_ThatDotnetWouldReadAsMoreThanAFilter(string filter)
    {
        // The command line of .NET passes the filter on to the build in quotes, so the first of these sets a property that runs a command.
        // It reads a value with '@' in front as the name of a file with options, and one with a hyphen as an option.
        var actual = await execute(JsonSerializer.Serialize(new { filter }), new CommandResult(0, passedOutput));

        actual.Status.Should().Be(ToolStatus.Failed);
        actual.Content.Should().Contain("'FullyQualifiedName~OrderTests'");
        commands.Should().BeEmpty();
        approval.Requests.Should().BeEmpty();
        session.TestRuns.Should().BeEmpty();
    }

    [Fact]
    public async Task ExecuteAsync_Should_AcceptAFilter_WithTheOtherCharactersOfItsLanguage()
    {
        const string filter = @"(FullyQualifiedName~Refunds|Category!=Slow)&Name!~Refunds\(amount: 5\)-@";

        await execute(JsonSerializer.Serialize(new { filter }), new CommandResult(0, passedOutput));

        commands.Should().ContainSingle().Which.Should().Equal("test", "--nologo", "--filter", filter);
    }

    [Fact]
    public async Task ExecuteAsync_Should_KeepAFilteredRunAsEvidence_WithoutChangingTheVerification()
    {
        await execute("{}", new CommandResult(0, passedOutput), withResultFiles: true, ("A", "Passed"), ("B", "Passed"));
        session.SetReview(new ReviewReport([], "Reviewed."));

        var actual = await execute(
            """{ "filter": "FullyQualifiedName~Refunds" }""",
            new CommandResult(1, failedOutput),
            withResultFiles: true,
            ("Shop.OrderTests.Refunds", "Failed"));

        // The filtered run reports its own outcome.
        actual.Status.Should().Be(ToolStatus.Failed);
        actual.Content.Should().Contain("2 failed test(s):");

        // The run of every test is still the verification of the session, with its tests and its review.
        session.Tests.Should().Be(VerificationState.Passed);
        session.TestCount.Should().Be(2);
        session.PassedTests.Should().BeEquivalentTo("A", "B");
        session.Review.Should().NotBeNull();
        session.TestRuns[1].Should().BeEquivalentTo(
            new TestRunRecord(0, string.Empty, "FullyQualifiedName~Refunds", false, 3, ["Shop.OrderTests.Refunds"]));
        session.TestRuns[1].IsBaseline.Should().BeFalse();
    }

    [Fact]
    public async Task ExecuteAsync_Should_NotVerifyAChange_When_AFilteredRunPasses()
    {
        session.RecordChange("src/Order.cs");

        var actual = await execute("""{ "filter": "FullyQualifiedName~Pays" }""", new CommandResult(0, passedOutput));

        actual.Status.Should().Be(ToolStatus.Succeeded);
        session.Tests.Should().Be(VerificationState.NotRun);
        session.TestRuns.Should().ContainSingle().Which.Succeeded.Should().BeTrue();
    }

    [Fact]
    public async Task ExecuteAsync_Should_FailAFilteredRun_When_NoTestMatchesTheFilter()
    {
        var actual = await execute("""{ "filter": "FullyQualifiedName~Nothing" }""", new CommandResult(0, "No test matches the given testcase filter."));

        actual.Status.Should().Be(ToolStatus.Failed);
        actual.Content.Should().Contain("No tests were executed.");
        session.TestRuns.Should().ContainSingle().Which.TestCount.Should().Be(0);
    }

    [Fact]
    public async Task ExecuteAsync_Should_CollectNamesButNoCoverage_When_ARunIsFiltered()
    {
        await execute(
            """{ "filter": "FullyQualifiedName~Pays" }""",
            new CommandResult(0, passedOutput),
            withResultFiles: true,
            ("Shop.OrderTests.Pays", "Passed"));

        commands[0].Should().ContainInOrder("--filter", "FullyQualifiedName~Pays", "--logger", "trx", "--results-directory");
        commands[0].Should().NotContain("--collect");
        session.TestCoverage.Should().BeNull();
        session.Tests.Should().Be(VerificationState.NotRun);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("""{ "filter": "FullyQualifiedName~Pays" }""")]
    public async Task ExecuteAsync_Should_DeleteTheResultFiles_When_TheyAreRead(string arguments)
    {
        await execute(arguments, new CommandResult(1, failedOutput), withResultFiles: true, ("Shop.OrderTests.Pays", "Failed"));

        session.TestRuns.Should().ContainSingle().Which.FailedTests.Should().Equal("Shop.OrderTests.Pays");
        resultsDirectory.Should().NotBeNull();
        Directory.Exists(resultsDirectory).Should().BeFalse();
    }

    [Fact]
    public async Task ExecuteAsync_Should_DeleteTheResultFiles_When_TheRunIsStopped()
    {
        whenResultsAreWritten = _ => throw new OperationCanceledException();

        var act = () => execute("{}", new CommandResult(0, passedOutput), withResultFiles: true, ("Shop.OrderTests.Pays", "Passed"));

        await act.Should().ThrowAsync<OperationCanceledException>();
        resultsDirectory.Should().NotBeNull();
        Directory.Exists(resultsDirectory).Should().BeFalse();
    }

    [Fact]
    public async Task ExecuteAsync_Should_EndAsTheTestsDid_When_AProgramStillHoldsAResultFile()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Only Windows keeps a file that a program holds open.");

        FileStream? held = null;
        whenResultsAreWritten = directory =>
            held = new(Path.Combine(directory, "coverage.log"), FileMode.Create, FileAccess.ReadWrite, FileShare.None);

        var actual = await execute("{}", new CommandResult(0, passedOutput), withResultFiles: true, ("Shop.OrderTests.Pays", "Passed"));

        File.Exists(held!.Name).Should().BeTrue();
        await held.DisposeAsync();
        actual.Status.Should().Be(ToolStatus.Succeeded);
        session.Tests.Should().Be(VerificationState.Passed);
        session.PassedTests.Should().BeEquivalentTo("Shop.OrderTests.Pays");
    }

    [Fact]
    public async Task ExecuteAsync_Should_RunEveryTest_When_TheFilterIsBlank()
    {
        await execute("""{ "filter": "  " }""", new CommandResult(0, passedOutput));

        commands[0].Should().Equal("test", "--nologo");
        session.Tests.Should().Be(VerificationState.Passed);
        session.TestRuns[0].Filter.Should().BeEmpty();
    }

    private async Task<ToolResult> execute(
        string arguments,
        CommandResult result,
        bool withResultFiles = false,
        params (string Name, string Outcome)[] outcomes)
    {
        var runner = Substitute.For<ICommandRunner>();
        runner.RunAsync("dotnet", Arg.Any<IReadOnlyList<string>>(), Root, Arg.Any<CancellationToken>()).Returns(call =>
        {
            var commandArguments = call.ArgAt<IReadOnlyList<string>>(1);

            commands.Add(commandArguments);

            if (withResultFiles)
            {
                resultsDirectory = commandArguments[commandArguments.ToList().IndexOf("--results-directory") + 1];
                Directory.CreateDirectory(resultsDirectory);
                File.WriteAllText(Path.Combine(resultsDirectory, "run.trx"), TestResultFiles.Create(outcomes));
                whenResultsAreWritten(resultsDirectory);
            }

            return Task.FromResult(result);
        });

        IReviewChangeInputCollector? collector = null;

        if (withResultFiles)
        {
            collector = Substitute.For<IReviewChangeInputCollector>();
            collector.CollectAsync(Root, Arg.Any<CancellationToken>()).Returns(new ReviewChangeInput(string.Empty, string.Empty, []));
        }

        var tool = new RunTestsTool(PathPolicy, runner, approval, Root, session, new TestFailureParser(), new BuildDiagnosticParser(), collector);

        return await tool.ExecuteAsync(CreateCall("run_tests", arguments), TestContext.Current.CancellationToken);
    }
}
