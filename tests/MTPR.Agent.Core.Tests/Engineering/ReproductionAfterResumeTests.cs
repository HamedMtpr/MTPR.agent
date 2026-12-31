using System.Text.Json.Nodes;
using MTPR.Agent.Core.Engineering;
using MTPR.Agent.Core.Models.Coding;
using MTPR.Agent.Core.Tests.TestDoubles;
using MTPR.Agent.Core.Tests.Tools;
using static MTPR.Agent.Core.Tests.Engineering.EngineeringTestData;

namespace MTPR.Agent.Core.Tests.Engineering;

/// <summary>
/// A test can reproduce a bug in one run of a task, and the fix can follow in a later one. The checkpoint between the two says which test it was.
/// </summary>
public sealed class ReproductionAfterResumeTests : WorkspaceTestBase
{
    // The test runner cuts a long argument off, so every row of the theory that starts like this has one name.
    private const string cutOff = "Shop.OrderTests.Refunds(reason: \"The parcel arrived two weeks after the day that wa\"\u00B7\u00B7\u00B7)";

    private static readonly TestIdentity reproducing = TestOf(cutOff, "1");
    private static readonly TestIdentity other = TestOf(cutOff, "2");

    private static CancellationToken token => TestContext.Current.CancellationToken;

    private FileTaskCheckpointStore store => new(PathOf("tasks"));

    [Fact]
    public async Task Resume_Should_PreserveTheIdentityOfTheReproducingTest()
    {
        var session = await resumeAsync();
        PassEveryTest(session, other, reproducing);

        EngineeringEvidence.FindMissing(session).Should().BeEmpty();
        EngineeringEvidence.FixedTests(session).Should().Equal(reproducing);
    }

    [Fact]
    public async Task Resume_Should_StillTellTheReproducingTest_FromAnotherOneWithItsName()
    {
        var session = await resumeAsync();
        PassEveryTest(session, other);

        EngineeringEvidence.FindMissing(session).Should().ContainSingle().Which.Should().Contain($"nothing shows that it is the one that failed: {cutOff}.");
        EngineeringEvidence.FixedTests(session).Should().BeEmpty();
    }

    [Fact]
    public async Task Resume_Should_NeedTheReproductionAgain_When_AnEarlierVersionOnlyKeptTheNameOfTheTest()
    {
        await saveAsync();
        var file = PathOf("tasks/task-1.json");
        var document = JsonNode.Parse(await File.ReadAllTextAsync(file, token))!;
        document["task"]!["testRuns"]![0]!.AsObject().Remove("failedIdentities").Should().BeTrue();
        await File.WriteAllTextAsync(file, document.ToJsonString(), token);

        var session = await restoreAsync();
        PassEveryTest(session, other, reproducing);

        // The name says that one of the two failed, and not which.
        EngineeringEvidence.FindMissing(session).Should().ContainSingle().Which.Should().Contain($"nothing shows that it is the one that failed: {cutOff}.");

        // The task is not lost. The test fails without the fix once more, and then the run of every test shows that it passes.
        session.RecordTestRun(FailedRun(session.ChangedPaths.Count, "Name~Refunds", reproducing), []);
        PassEveryTest(session, other, reproducing);

        EngineeringEvidence.FindMissing(session).Should().BeEmpty();
        EngineeringEvidence.FixedTests(session).Should().Equal(reproducing);
    }

    private Task saveAsync() =>
        store.SaveAsync(Checkpoint() with { TestRuns = [FailedRun(1, "Name~Refunds", reproducing)] }, token);

    // Another object reads the file, as in a new process that continues the task.
    private async Task<CodingSession> restoreAsync()
    {
        var session = new CodingSession();

        await new TaskCheckpointer(store, session, new FixedTimeProvider(Started)).ResumeAsync("task-1", token);

        return session;
    }

    private async Task<CodingSession> resumeAsync()
    {
        await saveAsync();

        return await restoreAsync();
    }
}
