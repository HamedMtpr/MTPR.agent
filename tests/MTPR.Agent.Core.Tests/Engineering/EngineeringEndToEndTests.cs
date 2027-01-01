using System.Text.Json;
using System.Xml.Linq;
using MTPR.Agent.Core.Engineering;
using MTPR.Agent.Core.Factories;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Models.Agents;
using MTPR.Agent.Core.Models.Coding;
using MTPR.Agent.Core.Models.Engineering;
using MTPR.Agent.Core.Options;
using MTPR.Agent.Core.Policies;
using MTPR.Agent.Core.Runners;
using MTPR.Agent.Core.Tests.TestDoubles;
using MTPR.Agent.Core.Tests.Tools;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Engineering;

/// <summary>
/// Runs the engineering agent, as it is assembled in production, on a real project with the real compiler, test runner and Git.
/// Only the language model is scripted.
/// </summary>
[Trait("Category", "EndToEnd")]
public sealed partial class EngineeringEndToEndTests : WorkspaceTestBase, IDisposable
{
    private const string testTarget = "tests/App.Tests.csproj";
    private const string targetArguments = """{"target":"tests/App.Tests.csproj"}""";
    private const string reproducingTest = "App.Tests.PriceCalculatorTests.Total_Should_ApplyTheDiscountOnce";

    private readonly ProcessCommandRunner commands = new();
    private readonly StubApprovalService approval = new(approved: true);
    private readonly SpyAgentLogger logger = new();
    private readonly CommandAllowListPolicy policy = new(["git", "dotnet"]);

    private string workspace => PathOf("workspace");

    private string checkpoints => PathOf(Path.Combine("state", "tasks"));

    public new void Dispose()
    {
        var gitDirectory = Path.Combine(workspace, ".git");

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
    public async Task BugFix_IsReproduced_ContinuedAfterTheIterationLimit_AndPreparedForAPullRequest()
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        timeout.CancelAfter(TestTimeLimits.RealDotnet);
        var token = timeout.Token;
        await createWorkspaceAsync(
            token,
            ("src/PriceCalculator.cs", calculatorWithBug),
            ("tests/PriceCalculatorTests.cs", calculatorTests));

        const string description = "Two items of 100 with a discount of 10 percent cost 160. They must cost 180.";
        const string cause = "PriceCalculator.Total subtracts the discount twice.";
        var options = new EngineeringOptions(checkpoints, requirePullRequest: true);
        var store = new FileTaskCheckpointStore(checkpoints);

        // The first run reproduces the bug with a failing test, tries to complete too early, records what it found out,
        // and runs out of iterations before it fixed anything.
        var firstModel = new StubLanguageModel(
            respond(toolCall("write_file", JsonSerializer.Serialize(new { path = "tests/PriceCalculatorTests.cs", content = calculatorTestsWithReproduction }))),
            respond(toolCall("run_tests", """{"target":"tests/App.Tests.csproj","filter":"FullyQualifiedName~Total_Should_ApplyTheDiscountOnce"}""")),
            respond(toolCall("complete_task", "{}")),
            respond(toolCall("record_progress", JsonSerializer.Serialize(new { notes = cause }))),
            respond(toolCall("update_plan", """{"steps":[{"description":"Reproduce the bug","status":"done"},{"description":"Fix the cause","status":"pending"}]}""")));
        var firstRunner = AgentRunnerFactory.CreateForEngineering(
            firstModel, workspace, commands, policy, approval, logger, new AgentOptions("model", maxIterations: 5), options);

        var stopped = await firstRunner.RunAsync(new EngineeringTask(description, EngineeringTaskKind.BugFix, testTarget, "discount-bug"), token);

        stopped.Status.Should().Be(AgentStatus.IterationLimitReached, stopped.Summary);

        // The filtered run fails because of the bug. It is evidence, and it verifies nothing.
        firstModel.Conversations[2][^1].Content.Should().Contain("1 failed test(s):").And.Contain("Total_Should_ApplyTheDiscountOnce");
        firstModel.Conversations[3][^1].Content.Should()
            .Contain("The tests must pass after the last change (current state: NotRun).")
            .And.Contain("The cause of the bug was not recorded. Describe it with record_progress.")
            .And.NotContain("The bug was not reproduced");

        var interrupted = await store.FindAsync("discount-bug", token);

        interrupted!.Status.Should().Be(AgentStatus.IterationLimitReached);
        interrupted.Iterations.Should().Be(5);
        interrupted.ProgressNotes.Should().Be(cause);
        interrupted.ChangedPaths.Should().Equal("tests/PriceCalculatorTests.cs");
        interrupted.ReviewBaseCommit.Should().HaveLength(40);
        interrupted.TestRuns.Should().BeEquivalentTo(
        [
            new TestRunRecord(1, testTarget, "FullyQualifiedName~Total_Should_ApplyTheDiscountOnce", false, 1, [reproducingTest])
            {
                FailedIdentities = [new("tests/bin/Debug/net10.0/App.Tests.dll", reproducingTest, reproducingTest, string.Empty)]
            }
        ]);

        // A new runner continues the task. It knows the workspace and the checkpoint, and nothing else of the first run.
        // The review invokes the independent reviewer on the same model, so the tenth response is the answer of the reviewer.
        var secondModel = new StubLanguageModel(
            respond(toolCall("git", """{"operation":"summary"}""")),
            respond(toolCall("edit_file", JsonSerializer.Serialize(new
            {
                path = "src/PriceCalculator.cs",
                edits = new[] { new { old_text = "return subtotal - discount - discount;", new_text = "return subtotal - discount;" } }
            }))),
            respond(toolCall("git", """{"operation":"create_branch","branch":"fix/discount"}""")),
            respond(toolCall("git", """{"operation":"add","paths":["src/PriceCalculator.cs","tests/PriceCalculatorTests.cs"]}""")),
            respond(toolCall("git", """{"operation":"commit","message":"fix(pricing): apply the discount once"}""")),
            respond(toolCall("update_plan", """{"steps":[{"description":"Reproduce the bug","status":"done"},{"description":"Fix the cause","status":"done"}]}""")),
            respond(toolCall("build_project", targetArguments)),
            respond(toolCall("run_tests", targetArguments)),
            respond(toolCall("review_code", "{}")),
            respond("""{"complete":true,"issues":[]}"""),
            respond(toolCall("complete_task", "{}")),
            respond(toolCall("prepare_pull_request", JsonSerializer.Serialize(new
            {
                title = "fix(pricing): apply the discount once",
                summary = "The total subtracted the discount twice. It is subtracted once now, and a test shows it."
            }))),
            respond(toolCall("complete_task", "{}")),
            respond("The discount is applied once, and the pull request is prepared."));
        var secondRunner = AgentRunnerFactory.CreateForEngineering(
            secondModel, workspace, commands, policy, approval, logger, new AgentOptions("model"), options);

        var actual = await secondRunner.ResumeAsync("discount-bug", token);

        actual.Status.Should().Be(AgentStatus.Succeeded, actual.Summary);
        actual.Summary.Should().Be("The discount is applied once, and the pull request is prepared.");

        // The new run starts with the task, the workflow of its kind and what the earlier run left.
        var instructions = secondModel.Conversations[0][0].Content.ReplaceLineEndings("\n");

        secondModel.Conversations[0][1].Content.Should().Be(description);
        instructions.Should().Contain("Engineering workflow for a bug:");
        instructions.Should().Contain(
            "The task is continued. An earlier run worked on it. It ended with IterationLimitReached: Stopped after 5 iterations without completing the task.");
        instructions.Should().Contain("- [done] Reproduce the bug\n- [pending] Fix the cause\n");
        instructions.Should().Contain($"Progress notes:\n{cause}\n");
        instructions.Should().Contain("Changed files (1): tests/PriceCalculatorTests.cs\n");
        instructions.Should().Contain($"Tests that failed during the task: {reproducingTest}\n");
        secondModel.Conversations[1][^1].Content.Should().Contain("tests/PriceCalculatorTests.cs");

        // Everything but the pull request is met after the review: the test that failed in the first run passes now.
        secondModel.Conversations[11][^1].Content.Should().Contain(
            "No pull request is prepared for the current changes. Call prepare_pull_request after the last test run and the review.");
        secondModel.Conversations[11][^1].Content.Should().NotContain("must pass").And.NotContain("reproduc").And.NotContain("review_code");
        secondModel.Conversations[13][^1].Content.Should().Contain("All completion criteria are met");

        // The checkpoint of the finished task holds the pull request that the host can open.
        var finished = await store.FindAsync("discount-bug", token);

        finished!.Status.Should().Be(AgentStatus.Succeeded);
        finished.Runs.Should().Be(2);
        finished.Iterations.Should().Be(18);
        finished.PullRequest.Should().NotBeNull();
        finished.PullRequest!.Title.Should().Be("fix(pricing): apply the discount once");

        var body = finished.PullRequest.Body.ReplaceLineEndings("\n");

        body.Should().StartWith("## Summary\n\nThe total subtracted the discount twice. It is subtracted once now, and a test shows it.\n\n## Task\n\nBug fix: " + description);
        body.Should().Contain("Branch `fix/discount`, 1 commit(s) since the start of the task. 2 files changed, ");
        body.Should().Contain("- `src/PriceCalculator.cs` (modified)\n- `tests/PriceCalculatorTests.cs` (modified)\n");
        body.Should().MatchRegex(@"### Commits\n\n- [0-9a-f]{7,} fix\(pricing\): apply the discount once\n");
        body.Should().Contain("- [x] Reproduce the bug\n- [x] Fix the cause\n");
        body.Should().Contain("- Build: passed\n- Tests: passed, 2 executed\n");
        body.Should().Contain($"- Failed during the task and pass now: `{reproducingTest}`\n");
        body.Should().Contain("- Code review: no blocking issue");
        body.Should().EndWith($"## Notes\n\n{cause}");
        body.Should().NotContain("Not committed");

        logger.Events.Select(agentEvent => agentEvent.Kind).Should()
            .Contain([AgentEventKind.TaskStarted, AgentEventKind.TaskResumed])
            .And.EndWith([AgentEventKind.RunCompleted, AgentEventKind.CheckpointSaved]);

        // A task that is complete cannot be continued.
        var again = () => AgentRunnerFactory
            .CreateForEngineering(new StubLanguageModel(), workspace, commands, policy, approval, logger, new AgentOptions("model"), options)
            .ResumeAsync("discount-bug", token);

        await again.Should().ThrowAsync<InvalidOperationException>().WithMessage("The task 'discount-bug' is complete; there is nothing to continue.");
    }

    [Fact]
    [Trait("Category", "RealDotnet")]
    public async Task BugFix_Should_NotComplete_When_OnlyAnotherTestCaseWithTheSameNamePasses()
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        timeout.CancelAfter(TestTimeLimits.RealDotnet);
        var token = timeout.Token;
        await createWorkspaceAsync(token, ("src/Slug.cs", slugWithBug), ("tests/SlugTests.cs", slugTests));

        // The scripted author reproduces the bug with a second title in the theory, changes the code without fixing it, and takes the title out again.
        // It is stopped by the completion check, puts the title back and fixes the bug.
        var model = new StubLanguageModel(
            respond(toolCall("write_file", JsonSerializer.Serialize(new { path = "tests/SlugTests.cs", content = slugTestsWithReproduction }))),
            respond(toolCall("run_tests", targetArguments)),
            respond(toolCall("record_progress", """{"notes":"Slug.Of writes a hyphen for every space and not for every gap between two words."}""")),
            respond(toolCall("edit_file", editOf("src/Slug.cs", slugStatement, slugStatementWithoutEffect))),
            respond(toolCall("write_file", JsonSerializer.Serialize(new { path = "tests/SlugTests.cs", content = slugTests }))),
            respond(toolCall("build_project", targetArguments)),
            respond(toolCall("run_tests", targetArguments)),
            respond(toolCall("review_code", "{}")),
            respond("""{"complete":true,"issues":[]}"""),
            respond(toolCall("complete_task", "{}")),
            respond(toolCall("write_file", JsonSerializer.Serialize(new { path = "tests/SlugTests.cs", content = slugTestsWithReproduction }))),
            respond(toolCall("edit_file", editOf("src/Slug.cs", slugStatementWithoutEffect, slugStatementOfTheFix))),
            respond(toolCall("build_project", targetArguments)),
            respond(toolCall("run_tests", targetArguments)),
            respond(toolCall("review_code", "{}")),
            respond("""{"complete":true,"issues":[]}"""),
            respond(toolCall("complete_task", "{}")),
            respond("Two spaces between two words give one hyphen now."));
        var runner = AgentRunnerFactory.CreateForEngineering(
            model, workspace, commands, policy, approval, logger, new AgentOptions("model", maxIterations: 30), new EngineeringOptions(checkpoints));

        var actual = await runner.RunAsync(
            new EngineeringTask("Two spaces between two words give two hyphens. They must give one.", EngineeringTaskKind.BugFix, testTarget, "one-hyphen"),
            token);

        actual.Status.Should().Be(AgentStatus.Succeeded, actual.Summary);

        // The test runner shows both titles of the theory with one name, because it cuts them off before they differ.
        const string name = "App.Tests.SlugTests.Of_Should_SeparateTheWordsByOneHyphen(title: \"The quick brown fox jumps over the lazy dog and sl\"\u00B7\u00B7\u00B7)";

        model.Conversations[2][^1].Content.Should().Contain("1 failed test(s):").And.Contain("Of_Should_SeparateTheWordsByOneHyphen");

        // The case that failed is gone. Every other criterion is met, and the case that passes under its name proves nothing.
        model.Conversations[10][^1].Content.Should()
            .Contain($"A test of the same name passes, but nothing shows that it is the one that failed: {name}.")
            .And.NotContain("must pass").And.NotContain("does not cover").And.NotContain("review_code");
        model.Conversations[17][^1].Content.Should().Contain("All completion criteria are met");

        var checkpoint = await new FileTaskCheckpointStore(checkpoints).FindAsync("one-hyphen", token);

        checkpoint!.TestRuns.Select(run => (run.Succeeded, run.TestCount)).Should().Equal((false, 2), (true, 1), (true, 2));
        checkpoint.TestRuns[0].FailedTests.Should().Equal(name);

        // What the test framework gave to the case tells it from the other one.
        var failed = checkpoint.TestRuns[0].FailedIdentities.Should().ContainSingle().Which;
        failed.Method.Should().Be("App.Tests.SlugTests.Of_Should_SeparateTheWordsByOneHyphen");
        failed.Name.Should().Be(name);
        failed.Case.Should().NotBeEmpty();
    }

    [Fact]
    [Trait("Category", "RealDotnet")]
    public async Task BugFix_Should_NotComplete_When_TheTestFailsAfterTheRunOfEveryTest()
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        timeout.CancelAfter(TestTimeLimits.RealDotnet);
        var token = timeout.Token;
        await createWorkspaceAsync(
            token,
            ("src/Shipping.cs", shippingWithBug),
            ("tests/ByName.cs", orderByName),
            ("tests/ShippingTests.cs", shippingTests));

        // The new test passes among the others, because it finds the price that another test has set. Alone it shows the bug.
        // The scripted author wants to complete right after that failure, and again after it ran every test once more without fixing anything.
        var model = new StubLanguageModel(
            respond(toolCall("write_file", JsonSerializer.Serialize(new { path = "tests/ShippingTests.cs", content = shippingTestsWithReproduction }))),
            respond(toolCall("build_project", targetArguments)),
            respond(toolCall("run_tests", targetArguments)),
            respond(toolCall("run_tests", """{"target":"tests/App.Tests.csproj","filter":"FullyQualifiedName~Cost_Should_UseTheUsualPrice"}""")),
            respond(toolCall("record_progress", """{"notes":"Shipping has no price until somebody sets one."}""")),
            respond(toolCall("review_code", "{}")),
            respond("""{"complete":true,"issues":[]}"""),
            respond(toolCall("complete_task", "{}")),
            respond(toolCall("run_tests", targetArguments)),
            respond(toolCall("review_code", "{}")),
            respond("""{"complete":true,"issues":[]}"""),
            respond(toolCall("complete_task", "{}")),
            respond(toolCall("edit_file", editOf("src/Shipping.cs", shippingPrice, shippingPriceOfTheFix))),
            respond(toolCall("build_project", targetArguments)),
            respond(toolCall("run_tests", targetArguments)),
            respond(toolCall("review_code", "{}")),
            respond("""{"complete":true,"issues":[]}"""),
            respond(toolCall("complete_task", "{}")),
            respond("The shipping costs the usual price until another one is set."));
        var runner = AgentRunnerFactory.CreateForEngineering(
            model, workspace, commands, policy, approval, logger, new AgentOptions("model", maxIterations: 30), new EngineeringOptions(checkpoints));

        var actual = await runner.RunAsync(
            new EngineeringTask(
                "The shipping costs nothing until a price is set. It must cost 2 per kilogram.", EngineeringTaskKind.BugFix, testTarget, "usual-price"),
            token);

        actual.Status.Should().Be(AgentStatus.Succeeded, actual.Summary);

        const string name = "App.Tests.ShippingTests.Cost_Should_UseTheUsualPrice_BeforeOneIsSet";

        model.Conversations[4][^1].Content.Should().Contain("1 failed test(s):").And.Contain(name);

        // Every other criterion is met. The success of the run before the failure proves nothing.
        model.Conversations[8][^1].Content.Should()
            .Contain($"The last run of every test passed, but a later run with a filter failed: {name}.")
            .And.NotContain("must pass").And.NotContain("does not cover").And.NotContain("review_code");

        // Now the success comes after the failure, and still nothing was fixed in between.
        model.Conversations[12][^1].Content.Should()
            .Contain($"These tests failed during the task and pass now, both with the same code: {name}.")
            .And.NotContain("must pass").And.NotContain("does not cover").And.NotContain("review_code");
        model.Conversations[18][^1].Content.Should().Contain("All completion criteria are met");

        var checkpoint = await new FileTaskCheckpointStore(checkpoints).FindAsync("usual-price", token);

        checkpoint!.TestRuns.Select(run => (run.Filter.Length > 0, run.Succeeded, run.TestCount)).Should()
            .Equal((false, true, 2), (true, false, 1), (false, true, 2), (false, true, 2));
        checkpoint.TestRuns[1].FailedIdentities.Should().Equal(new TestIdentity("tests/bin/Debug/net10.0/App.Tests.dll", name, name, string.Empty));
    }

    [Fact]
    [Trait("Category", "RealDotnet")]
    public async Task BugFix_Should_NotComplete_When_AnEditRewritesTheSameContentAfterTheFailure()
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        timeout.CancelAfter(TestTimeLimits.RealDotnet);
        var token = timeout.Token;
        await createWorkspaceAsync(
            token,
            ("src/Shipping.cs", shippingWithBug),
            ("tests/ByName.cs", orderByName),
            ("tests/ShippingTests.cs", shippingTests));

        // The new test shows the bug only when it runs alone. The scripted author replaces a statement with itself after that failure.
        // The call succeeds, the tests pass among the others as they did before, and the bug is still there.
        var model = new StubLanguageModel(
            respond(toolCall("write_file", JsonSerializer.Serialize(new { path = "tests/ShippingTests.cs", content = shippingTestsWithReproduction }))),
            respond(toolCall("build_project", targetArguments)),
            respond(toolCall("run_tests", targetArguments)),
            respond(toolCall("run_tests", """{"target":"tests/App.Tests.csproj","filter":"FullyQualifiedName~Cost_Should_UseTheUsualPrice"}""")),
            respond(toolCall("record_progress", """{"notes":"Shipping has no price until somebody sets one."}""")),
            respond(toolCall("edit_file", editOf("src/Shipping.cs", shippingPrice, shippingPrice))),
            respond(toolCall("build_project", targetArguments)),
            respond(toolCall("run_tests", targetArguments)),
            respond(toolCall("review_code", "{}")),
            respond("""{"complete":true,"issues":[]}"""),
            respond(toolCall("complete_task", "{}")),
            respond(toolCall("edit_file", editOf("src/Shipping.cs", shippingPrice, shippingPriceOfTheFix))),
            respond(toolCall("build_project", targetArguments)),
            respond(toolCall("run_tests", targetArguments)),
            respond(toolCall("review_code", "{}")),
            respond("""{"complete":true,"issues":[]}"""),
            respond(toolCall("complete_task", "{}")),
            respond("The shipping costs the usual price until another one is set."));
        var runner = AgentRunnerFactory.CreateForEngineering(
            model, workspace, commands, policy, approval, logger, new AgentOptions("model", maxIterations: 30), new EngineeringOptions(checkpoints));

        var actual = await runner.RunAsync(
            new EngineeringTask(
                "The shipping costs nothing until a price is set. It must cost 2 per kilogram.", EngineeringTaskKind.BugFix, testTarget, "same-price"),
            token);

        actual.Status.Should().Be(AgentStatus.Succeeded, actual.Summary);

        const string name = "App.Tests.ShippingTests.Cost_Should_UseTheUsualPrice_BeforeOneIsSet";

        model.Conversations[6][^1].Content.Should().Contain("'src/Shipping.cs' has this content already, so the call changed nothing.");

        // Every other criterion is met. That a tool succeeded between the failure and the success is no fix.
        model.Conversations[11][^1].Content.Should()
            .Contain($"These tests failed during the task and pass now, both with the same code: {name}.")
            .And.NotContain("must pass").And.NotContain("does not cover").And.NotContain("review_code");
        model.Conversations[17][^1].Content.Should().Contain("All completion criteria are met");

        var checkpoint = await new FileTaskCheckpointStore(checkpoints).FindAsync("same-price", token);

        // The run before the real fix had made one change: the one of the tests.
        checkpoint!.TestRuns.Select(run => (run.ChangesBefore, run.Filter.Length > 0, run.Succeeded, run.TestCount)).Should()
            .Equal((1, false, true, 2), (1, true, false, 1), (1, false, true, 2), (2, false, true, 2));
        checkpoint.ChangedPaths.Should().Equal("tests/ShippingTests.cs", "src/Shipping.cs");
    }

    [Fact]
    [Trait("Category", "RealDotnet")]
    public async Task Refactoring_StartsFromTheTestsThatPass_AndCannotLoseOneOfThem()
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        timeout.CancelAfter(TestTimeLimits.RealDotnet);
        var token = timeout.Token;
        await createWorkspaceAsync(
            token,
            ("src/PriceCalculator.cs", calculator),
            ("src/Invoice.cs", invoice),
            ("tests/PricingTests.cs", pricingTests));

        // The scripted author looks at what is not tested and at every use of the type, renames the type and its file,
        // loses a test on the way, is stopped by the completion check, and restores the test.
        var model = new StubLanguageModel(
            respond(toolCall("find_untested_code", "{}")),
            respond(toolCall("list_packages", "{}")),
            respond(toolCall("find_references", """{"name":"PriceCalculator"}""")),
            respond(toolCall("move_file", """{"source":"src/PriceCalculator.cs","destination":"src/Pricing.cs"}""")),
            respond(toolCall("edit_file", """{"path":"src/Pricing.cs","edits":[{"old_text":"public static class PriceCalculator","new_text":"public static class Pricing"}]}""")),
            respond(toolCall("edit_file", """{"path":"src/Invoice.cs","edits":[{"old_text":"PriceCalculator.Total","new_text":"Pricing.Total"}]}""")),
            respond(toolCall("write_file", JsonSerializer.Serialize(new { path = "tests/PricingTests.cs", content = pricingTestsWithALostTest }))),
            respond(toolCall("build_project", targetArguments)),
            respond(toolCall("run_tests", targetArguments)),
            respond(toolCall("complete_task", "{}")),
            respond(toolCall("write_file", JsonSerializer.Serialize(new { path = "tests/PricingTests.cs", content = pricingTestsAfterTheRename }))),
            respond(toolCall("build_project", targetArguments)),
            respond(toolCall("run_tests", targetArguments)),
            respond(toolCall("find_references", """{"name":"PriceCalculator"}""")),
            respond(toolCall("review_code", "{}")),
            respond("""{"complete":true,"issues":[]}"""),
            respond(toolCall("complete_task", "{}")),
            respond("PriceCalculator is named Pricing now."));
        var runner = AgentRunnerFactory.CreateForEngineering(
            model,
            workspace,
            commands,
            policy,
            approval,
            logger,
            new AgentOptions("model", maxIterations: 30),
            new EngineeringOptions(checkpoints),
            knowledge: WorkspaceKnowledgeFactory.Create(workspace, new KnowledgeOptions(), logger));

        var actual = await runner.RunAsync(
            new EngineeringTask("Rename the class PriceCalculator to Pricing.", EngineeringTaskKind.Refactoring, testTarget, "rename-pricing"),
            token);

        actual.Status.Should().Be(AgentStatus.Succeeded, actual.Summary);

        // The tests ran before the model was asked anything, and the run starts with their result.
        logger.Events.Select(agentEvent => agentEvent.Kind).Should()
            .StartWith([AgentEventKind.TaskStarted, AgentEventKind.BaselineCompleted, AgentEventKind.RunStarted]);
        logger.Events[1].Message.Should().Be("2 test(s) passed before the first change.");
        model.Conversations[0][0].Content.Should()
            .Contain("Engineering workflow for a refactoring.")
            .And.Contain("Before the first change 2 test(s) of 'tests/App.Tests.csproj' passed.");

        // The coverage of the baseline shows what no test executes: the shipping costs.
        var untested = model.Conversations[1][^1].Content.ReplaceLineEndings("\n");

        untested.Should().Contain("src/PriceCalculator.cs: 6 of 7 lines not executed\n    not executed: 17-24").And.NotContain("src/Invoice.cs");
        model.Conversations[2][^1].Content.ReplaceLineEndings("\n").Should().Contain("xunit.v3\n    3.2.2 in tests/App.Tests.csproj");

        // Every use of the type is known before it is renamed, and none is left afterwards.
        var references = model.Conversations[3][^1].Content.ReplaceLineEndings("\n");

        references.Should().StartWith("<tool_result").And.Contain("src/PriceCalculator.cs:6: declaration in App\n    public static class PriceCalculator");
        references.Should().Contain("src/Invoice.cs:12: use in App.Invoice.Describe");
        references.Should().Contain("tests/PricingTests.cs:6: use in App.Tests.PricingTests.Total_Should_MultiplyThePriceByTheQuantity");
        model.Conversations[14][^1].Content.Should().Contain("No references found.");

        // One test was lost while the tests still pass. Only the comparison with the baseline notices it.
        model.Conversations[9][^1].Content.Should().Contain("Passed!");
        model.Conversations[10][^1].Content.Should().Contain(
            "The last run of the tests of 'tests/App.Tests.csproj' executed 1 test(s), but 2 ran before the first change."
            + " No test may be lost: restore the missing tests.");
        model.Conversations[17][^1].Content.Should().Contain("All completion criteria are met");

        File.Exists(Path.Combine(workspace, "src", "PriceCalculator.cs")).Should().BeFalse();
        (await File.ReadAllTextAsync(Path.Combine(workspace, "src", "Pricing.cs"), token)).Should().Contain("public static class Pricing");

        var checkpoint = await new FileTaskCheckpointStore(checkpoints).FindAsync("rename-pricing", token);

        checkpoint!.Status.Should().Be(AgentStatus.Succeeded);
        checkpoint.ChangedPaths.Should().BeEquivalentTo("src/PriceCalculator.cs", "src/Pricing.cs", "src/Invoice.cs", "tests/PricingTests.cs");
        checkpoint.TestRuns.Select(run => (run.ChangesBefore == 0, run.Succeeded, run.TestCount)).Should().Equal((true, true, 2), (false, true, 1), (false, true, 2));
    }

    [Fact]
    [Trait("Category", "RealDotnet")]
    public async Task Refactoring_Should_NotComplete_WhenOnlyAnotherProjectWithADifferentCaseWasTested()
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        timeout.CancelAfter(TestTimeLimits.RealDotnet);
        var token = timeout.Token;
        await TestDirectory.CreateCaseSensitiveAsync(workspace, token);
        await createWorkspaceAsync(
            token,
            ("src/PriceCalculator.cs", calculator),
            ("src/Invoice.cs", invoice),
            ("tests/PricingTests.cs", pricingTests),
            ("TESTS/App.Tests.csproj", testProject),
            ("TESTS/QuantityTests.cs", quantityTests));

        // Both projects test the code that changes, and the other one has even more tests. The scripted author builds and tests only that one,
        // is stopped by the completion check, and runs the tests that the task started with.
        const string otherArguments = """{"target":"TESTS/App.Tests.csproj"}""";
        var model = new StubLanguageModel(
            respond(toolCall("edit_file", """{"path":"src/PriceCalculator.cs","edits":[{"old_text":"=> price * quantity;","new_text":"=> quantity * price;"}]}""")),
            respond(toolCall("build_project", otherArguments)),
            respond(toolCall("run_tests", otherArguments)),
            respond(toolCall("review_code", "{}")),
            respond("""{"complete":true,"issues":[]}"""),
            respond(toolCall("complete_task", "{}")),
            respond(toolCall("build_project", targetArguments)),
            respond(toolCall("run_tests", targetArguments)),
            respond(toolCall("review_code", "{}")),
            respond("""{"complete":true,"issues":[]}"""),
            respond(toolCall("complete_task", "{}")),
            respond("The total multiplies the quantity by the price now."));
        var runner = AgentRunnerFactory.CreateForEngineering(
            model, workspace, commands, policy, approval, logger, new AgentOptions("model", maxIterations: 30), new EngineeringOptions(checkpoints));

        var actual = await runner.RunAsync(
            new EngineeringTask("Multiply the quantity by the price.", EngineeringTaskKind.Refactoring, testTarget, "swap-factors"),
            token);

        actual.Status.Should().Be(AgentStatus.Succeeded, actual.Summary);
        logger.Events[1].Message.Should().Be("2 test(s) passed before the first change.");

        // The other project was built, its three tests passed and the review found nothing, so nothing but the baseline is open.
        model.Conversations[6][^1].Content.Should()
            .Contain(
                "The baseline of the task ran the tests of 'tests/App.Tests.csproj', and they did not run since the last change."
                + " Run them with run_tests, so that the task can show what it kept working.")
            .And.NotContain("must pass").And.NotContain("does not cover").And.NotContain("review_code");
        model.Conversations[11][^1].Content.Should().Contain("All completion criteria are met");

        var checkpoint = await new FileTaskCheckpointStore(checkpoints).FindAsync("swap-factors", token);

        checkpoint!.TestRuns.Select(run => (run.Target, run.Succeeded, run.TestCount)).Should()
            .Equal((testTarget, true, 2), ("TESTS/App.Tests.csproj", true, 3), (testTarget, true, 2));
    }

    private static LanguageModelResponse respond(string content) =>
        new(content, FinishReason.Stop, new TokenUsage(1, 1));

    private static string toolCall(string name, string argumentsJson) =>
        $"```tool_call\n{{\"name\":\"{name}\",\"arguments\":{argumentsJson}}}\n```";

    private static string editOf(string path, string oldText, string newText) =>
        JsonSerializer.Serialize(new { path, edits = new[] { new { old_text = oldText, new_text = newText } } });

    private async Task createWorkspaceAsync(CancellationToken token, params (string Path, string Content)[] sources)
    {
        var packages = Environment.GetEnvironmentVariable("NUGET_PACKAGES");

        if (string.IsNullOrWhiteSpace(packages))
        {
            packages = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".nuget", "packages");
        }

        var config = new XDocument(new XElement("configuration", new XElement("packageSources", new XElement("clear"),
            new XElement("add", new XAttribute("key", "cache"), new XAttribute("value", packages))),
            new XElement("auditSources", new XElement("clear"))));

        await writeAsync("NuGet.Config", config.ToString(), token);
        await writeAsync(".gitignore", "bin/\nobj/\nTestResults/\n", token);
        await writeAsync("src/App.csproj", libraryProject, token);
        await writeAsync("tests/App.Tests.csproj", testProject, token);

        foreach (var (path, content) in sources)
        {
            await writeAsync(path, content, token);
        }

        foreach (var arguments in new[] { new[] { "init" }, ["config", "user.email", "test@example.invalid"], ["config", "user.name", "Test"], ["add", "."], ["commit", "-m", "baseline"] })
        {
            var result = await commands.RunAsync("git", arguments, workspace, token);

            result.ExitCode.Should().Be(0, result.Output);
        }
    }

    private async Task writeAsync(string relativePath, string content, CancellationToken token)
    {
        var path = Path.Combine(workspace, relativePath);

        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await File.WriteAllTextAsync(path, content, token);
    }
}
