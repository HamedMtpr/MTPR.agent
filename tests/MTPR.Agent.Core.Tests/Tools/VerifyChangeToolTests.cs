using System.Text.Json;
using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Models.Coding;
using MTPR.Agent.Core.Tools;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Tools;

/// <summary>
/// The verification of a change in one call. Its steps are dispatched as calls of their own; what decides is the evidence that they left in the
/// session, and not their text.
/// </summary>
public sealed class VerifyChangeToolTests : UnitTest
{
    private const string target = "tests/App.Tests/App.Tests.csproj";

    private readonly CodingSession session = new();

    [Fact]
    public void Definition_Should_NameTheTool_ItsOptionalTarget_AndItsSteps()
    {
        var tool = new VerifyChangeTool(session);

        tool.Definition.Name.Should().Be(VerifyChangeTool.Name).And.Be("verify_change");
        tool.Definition.ParametersSchema.GetProperty("properties").GetProperty("target").GetProperty("type").GetString().Should().Be("string");
        tool.Definition.ParametersSchema.TryGetProperty("required", out _).Should().BeFalse();
        tool.StepNames.Should().Equal("build_project", "run_tests", "review_code");
    }

    [Fact]
    public async Task ExecuteAsync_Should_Fail_When_NoRunnerDispatchesTheSteps()
    {
        var actual = await new VerifyChangeTool(session).ExecuteAsync(callOf(target), CancellationToken.None);

        actual.Should().Be(new ToolResult(
            "call-1-1",
            ToolStatus.Failed,
            "verify_change runs its steps through the runner of the agent, and no runner dispatched this call. Build, test and review with the single tools."));
    }

    [Fact]
    public async Task ExecuteAsync_Should_BuildTestAndReviewTheTarget_AsCallsOfTheirOwn()
    {
        var steps = new ScriptedSteps(session);

        var actual = await new VerifyChangeTool(session).ExecuteAsync(callOf(target) with { Steps = steps }, CancellationToken.None);

        actual.Status.Should().Be(ToolStatus.Succeeded, actual.Content);
        actual.CallId.Should().Be("call-1-1");
        actual.Content.Should().StartWith(
            $"Verified: '{target}' was built, its 3 test(s) passed, and the review found no error. The completion criteria still decide whether the task is complete.");
        actual.Content.ReplaceLineEndings("\n").Should().Contain("build_project (call-1-1.1): Succeeded\nbuild_project done.")
            .And.Contain("run_tests (call-1-1.2): Succeeded\nrun_tests done.")
            .And.Contain("review_code (call-1-1.3): Succeeded\nreview_code done.");

        // The build and the tests get the target of the call; the review reviews the changes, whatever the target.
        steps.Calls.Select(call => (call.Id, call.Name, call.Arguments.GetRawText())).Should().Equal(
            ("call-1-1.1", "build_project", $$"""{"target":"{{target}}"}"""),
            ("call-1-1.2", "run_tests", $$"""{"target":"{{target}}"}"""),
            ("call-1-1.3", "review_code", "{}"));
    }

    [Theory]
    [InlineData("./tests/App.Tests/App.Tests.csproj")]
    [InlineData("tests//App.Tests/App.Tests.csproj")]
    [InlineData(@"tests\App.Tests\App.Tests.csproj")]
    public async Task VerifyChange_Should_KeepTheEvidence_WhenTheTargetPathIsNormalized(string written)
    {
        // The tools of the steps record the target in one form, however the call writes it.
        var steps = new ScriptedSteps(session)
        {
            Evidence =
            {
                ["build_project"] = evidence => evidence.RecordBuild(true, target),
                ["run_tests"] = evidence => evidence.RecordTests(true, 3, target),
            },
        };
        var tool = new VerifyChangeTool(session, Path.Combine(Path.GetTempPath(), "workspace"));

        var actual = await tool.ExecuteAsync(callOf(written) with { Steps = steps }, CancellationToken.None);

        actual.Status.Should().Be(ToolStatus.Succeeded, actual.Content);
        actual.Content.Should().StartWith($"Verified: '{written}' was built, its 3 test(s) passed");
        steps.Calls.Take(2).Select(call => call.Arguments.GetProperty("target").GetString()).Should().Equal(written, written);
    }

    [Fact]
    public async Task VerifyChange_Should_RejectTheEvidenceOfAnotherProject_WhenOnlyTheCaseOfItsPathDiffers()
    {
        var workspace = Path.Combine(Path.GetTempPath(), $"mtpr-verify-{Guid.NewGuid():N}");

        try
        {
            await TestDirectory.CreateCaseSensitiveAsync(workspace, TestContext.Current.CancellationToken);
            Directory.CreateDirectory(Path.Combine(workspace, "tests"));
            Directory.CreateDirectory(Path.Combine(workspace, "TESTS"));
            var steps = new ScriptedSteps(session) { Evidence = { ["run_tests"] = evidence => evidence.RecordTests(true, 3, "TESTS/App.Tests.csproj") } };

            var actual = await new VerifyChangeTool(session, workspace).ExecuteAsync(callOf("tests/App.Tests.csproj") with { Steps = steps }, CancellationToken.None);

            actual.Status.Should().Be(ToolStatus.Failed);
            actual.Content.Should().StartWith("Not verified: The test run left no evidence that every test of the target ran and passed.");
        }
        finally
        {
            TestDirectory.Delete(workspace);
        }
    }

    [Fact]
    public async Task ExecuteAsync_Should_VerifyTheWorkspace_When_TheCallNamesNoTarget()
    {
        var steps = new ScriptedSteps(session);

        var actual = await new VerifyChangeTool(session).ExecuteAsync(
            new ToolCall("call-2-1", VerifyChangeTool.Name, JsonElement.Parse("{}")) { Steps = steps },
            CancellationToken.None);

        actual.Status.Should().Be(ToolStatus.Succeeded, actual.Content);
        actual.Content.Should().StartWith("Verified: the workspace was built, its 3 test(s) passed");
        steps.Calls.Select(call => call.Arguments.GetRawText()).Should().Equal("{}", "{}", "{}");
    }

    [Theory]
    [InlineData("build_project", ToolStatus.Failed, "build_project did not succeed.")]
    [InlineData("build_project", ToolStatus.Denied, "build_project was refused, so the change could not be verified.")]
    [InlineData("run_tests", ToolStatus.Failed, "run_tests did not succeed.")]
    [InlineData("run_tests", ToolStatus.Denied, "run_tests was refused, so the change could not be verified.")]
    [InlineData("review_code", ToolStatus.Failed, "review_code did not succeed.")]
    [InlineData("review_code", ToolStatus.Denied, "review_code was refused, so the change could not be verified.")]
    public async Task ExecuteAsync_Should_StopAtTheFirstStepThatDoesNotSucceed_WithTheStepAndItsReason(string step, ToolStatus status, string reason)
    {
        var steps = new ScriptedSteps(session) { Outcomes = { [step] = status } };

        var actual = await new VerifyChangeTool(session).ExecuteAsync(callOf(target) with { Steps = steps }, CancellationToken.None);

        // A refused step fails the verification: that the composite call ran does not mean that it was allowed to verify anything.
        actual.Status.Should().Be(ToolStatus.Failed);
        actual.Content.Should().StartWith($"Not verified: {reason} Fix the cause, and verify again.");
        actual.Content.Should().Contain($"{step} (call-1-1.");
        steps.Calls.Select(call => call.Name).Last().Should().Be(step, "nothing runs after the step that stopped the verification");
    }

    [Fact]
    public async Task ExecuteAsync_Should_Fail_When_ABuildSucceededWithoutEvidence()
    {
        var steps = new ScriptedSteps(session) { Evidence = { ["build_project"] = _ => { } } };

        var actual = await new VerifyChangeTool(session).ExecuteAsync(callOf(target) with { Steps = steps }, CancellationToken.None);

        actual.Status.Should().Be(ToolStatus.Failed);
        actual.Content.Should().StartWith("Not verified: The build left no evidence of a successful build of the target.");
        steps.Calls.Should().ContainSingle();
    }

    [Fact]
    public async Task ExecuteAsync_Should_Fail_When_TheBuildEvidenceIsOfAnotherTarget()
    {
        var steps = new ScriptedSteps(session) { Evidence = { ["build_project"] = evidence => evidence.RecordBuild(true, "Other.slnx") } };

        var actual = await new VerifyChangeTool(session).ExecuteAsync(callOf(target) with { Steps = steps }, CancellationToken.None);

        actual.Content.Should().StartWith("Not verified: The build left no evidence of a successful build of the target.");
    }

    [Theory]
    [InlineData(true, 0, target)]
    [InlineData(false, 3, target)]
    [InlineData(true, 3, "Other.slnx")]
    public async Task ExecuteAsync_Should_Fail_When_TheTestRunProvesNotThatEveryTestOfTheTargetPassed(bool passed, int count, string tested)
    {
        // No test at all is no evidence, nor a test run of another target.
        var steps = new ScriptedSteps(session) { Evidence = { ["run_tests"] = evidence => evidence.RecordTests(passed, count, tested) } };

        var actual = await new VerifyChangeTool(session).ExecuteAsync(callOf(target) with { Steps = steps }, CancellationToken.None);

        actual.Status.Should().Be(ToolStatus.Failed);
        actual.Content.Should().StartWith("Not verified: The test run left no evidence that every test of the target ran and passed.");
        steps.Calls.Select(call => call.Name).Should().Equal("build_project", "run_tests");
    }

    [Fact]
    public async Task ExecuteAsync_Should_Fail_When_TheReviewLeftNoReport()
    {
        var steps = new ScriptedSteps(session) { Evidence = { ["review_code"] = _ => { } } };

        var actual = await new VerifyChangeTool(session).ExecuteAsync(callOf(target) with { Steps = steps }, CancellationToken.None);

        actual.Content.Should().StartWith("Not verified: The review left no report.");
    }

    [Fact]
    public async Task ExecuteAsync_Should_Fail_When_TheReviewIsIncomplete()
    {
        var steps = new ScriptedSteps(session)
        {
            Evidence = { ["review_code"] = evidence => evidence.SetReview(new([], "Partial.", ["The reviewer did not answer.", "No coverage."])) },
        };

        var actual = await new VerifyChangeTool(session).ExecuteAsync(callOf(target) with { Steps = steps }, CancellationToken.None);

        // The review succeeded as a call, and is no approval.
        actual.Status.Should().Be(ToolStatus.Failed);
        actual.Content.Should().StartWith("Not verified: The review is incomplete: The reviewer did not answer.; No coverage. Fix the cause, and verify again.");
        actual.Content.Should().Contain("review_code (call-1-1.3): Succeeded");
    }

    [Fact]
    public async Task ExecuteAsync_Should_Fail_When_TheReviewFoundAnError_AndPass_WithWarningsAndInformation_AndNoReasonOfAnIncompleteReview()
    {
        ReviewIssue error = new(ReviewSeverity.Error, ReviewCategory.PotentialRegression, "The change breaks the parser.");
        ReviewIssue warning = new(ReviewSeverity.Warning, ReviewCategory.CodeQuality, "A long method.");
        ReviewIssue information = new(ReviewSeverity.Info, ReviewCategory.TestCoverage, "One more test would help.");
        var blocked = new ScriptedSteps(session) { Evidence = { ["review_code"] = evidence => evidence.SetReview(new([warning, error, error], "Errors.")) } };

        var actual = await new VerifyChangeTool(session).ExecuteAsync(callOf(target) with { Steps = blocked }, CancellationToken.None);

        actual.Content.Should().StartWith("Not verified: The review found 2 error(s), which block the verification.");

        var passed = new ScriptedSteps(session) { Evidence = { ["review_code"] = evidence => evidence.SetReview(new([warning, information], "Fine.", [])) } };

        (await new VerifyChangeTool(session).ExecuteAsync(callOf(target) with { Steps = passed }, CancellationToken.None)).Status.Should().Be(ToolStatus.Succeeded);
    }

    [Fact]
    public async Task ExecuteAsync_Should_Fail_When_TheEvidenceOfAnEarlierStepIsGoneAfterTheReview()
    {
        // The review step changed the workspace, which discards the build and the test run that it reviewed.
        var steps = new ScriptedSteps(session)
        {
            Evidence =
            {
                ["review_code"] = evidence =>
                {
                    evidence.SetReview(new([], "Fine."));
                    evidence.InvalidateVerification();
                    evidence.SetReview(new([], "Fine."));
                },
            },
        };

        var actual = await new VerifyChangeTool(session).ExecuteAsync(callOf(target) with { Steps = steps }, CancellationToken.None);

        actual.Status.Should().Be(ToolStatus.Failed);
        actual.Content.Should().StartWith("Not verified: After the review: The build left no evidence of a successful build of the target.");
    }

    [Fact]
    public async Task ExecuteAsync_Should_LetACancellationOfAStepEndTheCall()
    {
        var steps = new ScriptedSteps(session) { Cancelled = "run_tests" };

        var execute = () => new VerifyChangeTool(session).ExecuteAsync(callOf(target) with { Steps = steps }, CancellationToken.None);

        // The runner ends the run as cancelled; the verification claims nothing.
        await execute.Should().ThrowAsync<OperationCanceledException>();
        steps.Calls.Select(call => call.Name).Should().Equal("build_project", "run_tests");
    }

    [Theory]
    [InlineData("build_project", 1)]
    [InlineData("run_tests", 2)]
    [InlineData("review_code", 3)]
    public async Task ExecuteAsync_Should_EndAsCancelled_When_TheRunIsCancelledDuringAStepThatEndsNormally(string step, int dispatched)
    {
        using var cancellation = new CancellationTokenSource();
        var steps = new ScriptedSteps(session) { During = { [step] = cancellation.Cancel } };

        var execute = () => new VerifyChangeTool(session).ExecuteAsync(callOf(target) with { Steps = steps }, cancellation.Token);

        // The step succeeded and left its evidence. The verification still claims nothing and starts no further step: also not after the review,
        // whose success would otherwise be the success of the verification.
        await execute.Should().ThrowAsync<OperationCanceledException>();
        steps.Calls.Should().HaveCount(dispatched);
    }

    [Fact]
    public async Task ExecuteAsync_Should_RefuseACallWithoutArguments() =>
        await new VerifyChangeTool(session).Invoking(tool => tool.ExecuteAsync(null!, CancellationToken.None)).Should().ThrowAsync<ArgumentNullException>();

    private static ToolCall callOf(string target) =>
        new("call-1-1", VerifyChangeTool.Name, JsonElement.Parse(JsonSerializer.Serialize(new { target })));

    /// <summary>
    /// Runs the steps as a runner would, with a result and the evidence that a real tool leaves, unless a test chooses otherwise.
    /// </summary>
    private sealed class ScriptedSteps(CodingSession session) : IToolCallDispatcher
    {
        public List<ToolCall> Calls { get; } = [];

        public Dictionary<string, ToolStatus> Outcomes { get; } = [];

        public Dictionary<string, Action<CodingSession>> Evidence { get; } = [];

        /// <summary>
        /// Gets what happens while a step runs, before it ends normally: such as the cancellation of the run.
        /// </summary>
        public Dictionary<string, Action> During { get; } = [];

        public string? Cancelled { get; init; }

        public Task<ToolResult> DispatchAsync(ToolCall call, CancellationToken cancellationToken)
        {
            Calls.Add(call);

            if (call.Name == Cancelled)
            {
                throw new OperationCanceledException();
            }

            During.GetValueOrDefault(call.Name)?.Invoke();

            var status = Outcomes.GetValueOrDefault(call.Name, ToolStatus.Succeeded);
            var tested = call.Arguments.TryGetProperty("target", out var value) ? value.GetString()! : string.Empty;

            if (status == ToolStatus.Succeeded)
            {
                var evidence = Evidence.GetValueOrDefault(call.Name) ?? (call.Name switch
                {
                    "build_project" => (CodingSession recorded) => recorded.RecordBuild(true, tested),
                    "run_tests" => (CodingSession recorded) => recorded.RecordTests(true, 3, tested),
                    _ => (CodingSession recorded) => recorded.SetReview(new([], "No issue.")),
                });

                evidence(session);
            }

            return Task.FromResult(new ToolResult(call.Id, status, $"{call.Name} done."));
        }
    }
}
