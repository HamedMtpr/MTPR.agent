using MTPR.Agent.Core.Engineering;
using MTPR.Agent.Core.Models.Coding;
using MTPR.Agent.Core.Models.Engineering;
using MTPR.Agent.Core.Tests.Tools;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Engineering;

/// <summary>
/// Which test runs count as a run of the baseline of a task, in a workspace whose file system can be asked for its files.
/// </summary>
public sealed class EngineeringEvidenceTargetTests : WorkspaceTestBase
{
    private const string baselineTarget = "tests/Shop.Tests/Shop.Tests.csproj";

    private const string otherCase = "TESTS/shop.tests/Shop.Tests.csproj";

    private const string baselineDidNotRun =
        $"The baseline of the task ran the tests of '{baselineTarget}', and they did not run since the last change."
        + " Run them with run_tests, so that the task can show what it kept working.";

    [Fact]
    public async Task FindMissing_Should_RejectAnotherProject_WhenOnlyTheCaseOfItsPathDiffers()
    {
        var workspace = PathOf("workspace");
        await TestDirectory.CreateCaseSensitiveAsync(workspace, TestContext.Current.CancellationToken);
        createProject(workspace, baselineTarget);
        createProject(workspace, otherCase);

        // The other project has more tests, all of them pass, and still no test of the baseline ran.
        var session = refactored(baselineTarget, after: new(1, otherCase, string.Empty, true, 8, []));

        EngineeringEvidence.FindMissing(session, workspace).Should().Equal(baselineDidNotRun);
    }

    [Theory]
    [InlineData("./tests/Shop.Tests/Shop.Tests.csproj")]
    [InlineData("tests//Shop.Tests/Shop.Tests.csproj")]
    [InlineData(@"tests\Shop.Tests\Shop.Tests.csproj")]
    [InlineData("tests/Other/../Shop.Tests/Shop.Tests.csproj")]
    public void FindMissing_Should_AcceptAnotherSpelling_WhenItNamesTheSameFile(string target)
    {
        createProject(Root, baselineTarget);

        EngineeringEvidence.FindMissing(refactored(baselineTarget, after: passed(target)), Root).Should().BeEmpty();
        EngineeringEvidence.FindMissing(refactored(target, after: passed(baselineTarget)), Root).Should().BeEmpty();
    }

    [Fact]
    public void FindMissing_Should_AcceptTheFullPath_OfTheTargetOfTheBaseline()
    {
        createProject(Root, baselineTarget);

        EngineeringEvidence.FindMissing(refactored(baselineTarget, after: passed(PathOf(baselineTarget))), Root).Should().BeEmpty();
    }

    [Fact]
    public void FindMissing_Should_FollowTheFileSystem_WhenOnlyTheCaseOfATargetDiffers()
    {
        createProject(Root, baselineTarget);

        var actual = EngineeringEvidence.FindMissing(refactored(baselineTarget, after: passed(otherCase)), Root);

        // Where the file system finds the file by both paths, they are one target. Where it does not, the second path names no file at all.
        actual.Should().HaveCount(File.Exists(PathOf(otherCase)) ? 0 : 1);
    }

    [Theory]
    [InlineData(baselineTarget)]
    [InlineData("./tests/Shop.Tests/Shop.Tests.csproj")]
    public void FindMissing_Should_NotCountAFilteredRun_HoweverItsTargetIsWritten(string target)
    {
        createProject(Root, baselineTarget);

        var actual = EngineeringEvidence.FindMissing(refactored(baselineTarget, after: passed(target) with { Filter = "Name~Pays" }), Root);

        actual.Should().Equal(baselineDidNotRun);
    }

    [Theory]
    [InlineData("", "Shop.slnx", "the tests of the whole workspace")]
    [InlineData("Shop.slnx", "", "the tests of 'Shop.slnx'")]
    public void FindMissing_Should_TellTheWholeWorkspace_FromItsOnlySolution(string before, string after, string expected)
    {
        createProject(Root, "Shop.slnx");

        // The command without a target finds the solution by itself today, and something else as soon as a second one lies next to it.
        EngineeringEvidence.FindMissing(refactored(before, passed(after)), Root).Should().ContainSingle().Which.Should()
            .StartWith($"The baseline of the task ran {expected}, and they did not run since the last change.");
    }

    private static TestRunRecord passed(string target) => new(1, target, string.Empty, true, 5, []);

    private static CodingSession refactored(string target, TestRunRecord after)
    {
        CodingSession session = new();
        session.SetTaskKind(EngineeringTaskKind.Refactoring);
        session.RecordTestRun(new(0, target, string.Empty, true, 5, []), []);
        session.RecordChange("src/Order.cs");
        session.RecordTestRun(after, []);

        return session;
    }

    private static void createProject(string workspace, string path)
    {
        var file = Path.Combine(workspace, path);

        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, "<Project />");
    }
}
