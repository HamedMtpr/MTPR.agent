using System.Text.Json;
using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Engineering;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Models.Coding;
using MTPR.Agent.Core.Models.Engineering;
using MTPR.Agent.Core.Tests.TestDoubles;
using MTPR.Agent.Core.Tests.Tools;
using MTPR.Agent.Core.Tools;
using static MTPR.Agent.Core.Tests.Engineering.EngineeringTestData;

namespace MTPR.Agent.Core.Tests.Engineering;

/// <summary>
/// A fix leaves other code behind than that with which the test failed. Here the real file tools change the code, or only seem to.
/// </summary>
public sealed class EngineeringEvidenceChangeTests : WorkspaceTestBase
{
    private const string source = "src/Order.cs";
    private const string bug = "return 10;";
    private const string fix = "return 20;";

    private static readonly TestIdentity pays = TestOf("Shop.OrderTests.Pays");
    private static readonly TestIdentity refunds = TestOf("Shop.OrderTests.Refunds");

    private readonly CodingSession session = new();
    private readonly StubApprovalService approval = new(approved: true);

    public EngineeringEvidenceChangeTests()
    {
        Directory.CreateDirectory(PathOf("src"));
        File.WriteAllText(PathOf(source), bug);
        session.SetTaskKind(EngineeringTaskKind.BugFix);
        session.SetProgressNotes("The refund is rounded before the tax is added.");
    }

    [Theory]
    [InlineData(EngineeringTaskKind.BugFix, false)]
    [InlineData(EngineeringTaskKind.BugFix, true)]
    [InlineData(EngineeringTaskKind.RegressionFix, false)]
    [InlineData(EngineeringTaskKind.RegressionFix, true)]
    public async Task FindMissing_Should_RejectTheFix_When_AnIdenticalRewriteIsTheOnlyChangeAfterTheFailure(EngineeringTaskKind kind, bool writesTheWholeFile)
    {
        session.SetTaskKind(kind);
        await write("tests/OrderTests.cs", "the test of the refund");
        RunEveryTest(session, pays, refunds);
        fail(refunds);

        var rewrite = writesTheWholeFile ? await write(source, bug) : await edit(bug, bug);
        RunEveryTest(session, pays, refunds);

        rewrite.Status.Should().Be(ToolStatus.Succeeded);
        session.ChangedPaths.Should().Equal("tests/OrderTests.cs");
        expectThatNothingChanged();

        await edit(bug, fix);
        RunEveryTest(session, pays, refunds);

        EngineeringEvidence.FindMissing(session).Should().BeEmpty();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FindMissing_Should_RejectTheFix_When_TheTaskTookItBack(bool ranTheTestsBetween)
    {
        fail(refunds);
        await edit(bug, fix);

        if (ranTheTestsBetween)
        {
            RunEveryTest(session, pays, refunds);
            EngineeringEvidence.FindMissing(session).Should().BeEmpty();
        }

        await edit(fix, bug);
        RunEveryTest(session, pays, refunds);

        // Two calls changed the file, and now it is the one with which the test failed.
        session.ChangedPaths.Should().Equal(source, source);
        expectThatNothingChanged();
    }

    [Fact]
    public async Task FindMissing_Should_RejectTheFix_When_ACommandPutsTheOldContentBack()
    {
        fail(refunds);
        await edit(bug, fix);
        await execute(new WorkspaceChangingStubTool("run_command", () => File.WriteAllText(PathOf(source), bug)), new { command = "git checkout ." });
        RunEveryTest(session, pays, refunds);

        // The first change is known from the path of a call, and the second one from the comparison of the workspace.
        session.ChangedPaths.Should().Equal(source, source);
        expectThatNothingChanged();
    }

    [Fact]
    public async Task FindMissing_Should_RejectTheFix_When_AFileOnlyMovedAwayAndBack()
    {
        fail(refunds);
        await move(source, "src/Refund.cs");
        await move("src/Refund.cs", source);
        RunEveryTest(session, pays, refunds);

        expectThatNothingChanged();

        await move(source, "src/Refund.cs");
        RunEveryTest(session, pays, refunds);

        // The content is the same, and it stands in another file now.
        EngineeringEvidence.FindMissing(session).Should().BeEmpty();
    }

    [Fact]
    public async Task FindMissing_Should_AcceptTheFix_When_ItWasTakenOutAndPutBack_AsTheRejectionAsksFor()
    {
        await edit(bug, fix);
        fail(refunds);
        RunEveryTest(session, pays, refunds);

        expectThatNothingChanged();

        await edit(fix, bug);
        fail(refunds);
        await edit(bug, fix);
        RunEveryTest(session, pays, refunds);

        // The code is the one of the first failure again. What counts is that it is not the one of the last failure.
        EngineeringEvidence.FindMissing(session).Should().BeEmpty();
    }

    private void expectThatNothingChanged() =>
        EngineeringEvidence.FindMissing(session).Should().ContainSingle().Which.Should()
            .Contain("the task changed nothing between their last failure and their success: Shop.OrderTests.Refunds.");

    // A run of the tests that a filter chose.
    private void fail(TestIdentity test) => session.RecordTestRun(FailedRun(session.ChangedPaths.Count, "Name~Refunds", test), []);

    private Task<ToolResult> write(string path, string content) => execute(new WriteFileTool(PathPolicy, approval), new { path, content });

    private Task<ToolResult> edit(string oldText, string newText) =>
        execute(new EditFileTool(PathPolicy, approval), new { path = source, edits = new[] { new { old_text = oldText, new_text = newText } } });

    private Task<ToolResult> move(string from, string to) => execute(new MoveFileTool(PathPolicy, approval), new { source = from, destination = to });

    private Task<ToolResult> execute(ITool tool, object arguments) =>
        new ChangeTrackingTool(tool, session, Root)
            .ExecuteAsync(CreateCall(tool.Definition.Name, JsonSerializer.Serialize(arguments)), TestContext.Current.CancellationToken);
}
