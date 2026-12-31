using MTPR.Agent.Core.Models.Coding;
using MTPR.Agent.Core.Paths;
using MTPR.Agent.Core.Reviewers;
using MTPR.Agent.Core.Runners;
using MTPR.Agent.Core.Tests.Tools;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Reviewers;

public sealed class CurrentCoverageExecutionTests : WorkspaceTestBase
{
    [Theory]
    [InlineData("hits=\"0\"")]
    [InlineData("hits=\"abc\"")]
    [InlineData("hits=\"-1\"")]
    [InlineData("")]
    public void Format_ThrowsWhen_NoLineOfChangedFileIsExecuted(string hits)
    {
        var (session, changes) = arrange([report(classOf("src/A.cs", $"<line number=\"1\" {hits} />"))], "src/A.cs");

        var act = () => CurrentCoverageEvidence.Format(session, changes, Root);

        act.Should().Throw<InvalidOperationException>()
            .WithMessage("The tests did not execute any line of the changed production files: src/A.cs. Add tests that execute them.");
    }

    [Theory]
    [InlineData("src/A.CS")]
    [InlineData("src/A.Fs")]
    [InlineData("src/A.VB")]
    public void Format_ThrowsWhen_NoLineOfChangedFileIsExecuted_HoweverItsExtensionIsWritten(string file)
    {
        var (session, changes) = arrange([report(classOf(file, "<line number=\"1\" hits=\"0\" />"))], file);

        var act = () => CurrentCoverageEvidence.Format(session, changes, Root);

        act.Should().Throw<InvalidOperationException>()
            .WithMessage($"The tests did not execute any line of the changed production files: {file}. Add tests that execute them.");
    }

    [Fact]
    public void Format_NamesOnlyUnexecutedFilesWhen_OtherChangedFilesAreExecuted()
    {
        var classes = classOf("src/C.cs", "<line number=\"1\" hits=\"0\" />")
            + classOf("src/A.cs", "<line number=\"1\" hits=\"3\" />")
            + classOf("src/B.cs", "<line number=\"1\" hits=\"0\" /><line number=\"2\" hits=\"0\" />")
            + classOf("src/B.cs", "<line number=\"9\" hits=\"0\" />");
        var (session, changes) = arrange([report(classes)], "src/A.cs", "src/B.cs", "src/C.cs");

        var act = () => CurrentCoverageEvidence.Format(session, changes, Root);

        act.Should().Throw<InvalidOperationException>()
            .WithMessage("The tests did not execute any line of the changed production files: src/B.cs, src/C.cs. Add tests that execute them.");
    }

    [Fact]
    public void Format_ReturnsEvidenceWhen_AnotherClassExecutesChangedFile()
    {
        var classes = classOf("src/A.cs", "<line number=\"1\" hits=\"0\" />") + classOf("src/A.cs", "<line number=\"5\" hits=\"2\" />");
        var (session, changes) = arrange([report(classes)], "src/A.cs");

        var evidence = CurrentCoverageEvidence.Format(session, changes, Root);

        evidence.Should().Contain("hits=\\\"0\\\"").And.Contain("hits=\\\"2\\\"");
    }

    [Fact]
    public void Format_ReturnsEvidenceWhen_AnotherReportExecutesChangedFile()
    {
        var unexecuted = report(classOf("src/A.cs", "<line number=\"1\" hits=\"0\" />"));
        var executed = report(classOf("src/A.cs", "<line number=\"1\" hits=\"1\" />"));
        var (session, changes) = arrange([unexecuted, executed], "src/A.cs");

        var evidence = CurrentCoverageEvidence.Format(session, changes, Root);

        evidence.Should().Contain("hits=\\\"0\\\"").And.Contain("hits=\\\"1\\\"");
    }

    [Fact]
    public void Format_ReturnsEvidenceWhen_ChangedFileHasNoCoverableLine()
    {
        var (session, changes) = arrange([report(classOf("src/A.cs", ""))], "src/A.cs");

        var evidence = CurrentCoverageEvidence.Format(session, changes, Root);

        evidence.Should().Contain("src/A.cs");
    }

    [Theory]
    [InlineData("")]
    [InlineData("<line number=\"1\" hits=\"0\" />")]
    public void Format_NamesTheFilesOfAnEarlierMessage_ThatStillHaveTheContentThatWasVerified(string lines)
    {
        // The tests of this message are those of B. What an earlier message verified is not executed by them, and its report can leave it out.
        var classes = classOf("src/B.cs", "<line number=\"1\" hits=\"3\" />") + (lines.Length == 0 ? string.Empty : classOf("src/A.cs", lines));
        var (session, changes) = arrange([report(classes)], "src/A.cs", "src/B.cs");
        session.SetVerifiedEarlier(new Dictionary<string, string>
        {
            ["src/A.cs"] = ContentIdentity.Of(PathOf("src/A.cs")),
            ["src/B.cs"] = ContentIdentity.Of(PathOf("src/B.cs")),
        });

        var evidence = CurrentCoverageEvidence.Format(session, changes, Root);

        // A file that the tests of this message execute needs no word about an earlier one.
        evidence.Should().Contain("\"changedFilesVerifiedForEarlierMessages\":[\"src/A.cs\"]");
    }

    [Fact]
    public void Format_ThrowsWhen_AFileOfAnEarlierMessageChangedSinceItWasVerified()
    {
        var (session, changes) = arrange([report(classOf("src/B.cs", "<line number=\"1\" hits=\"3\" />"))], "src/A.cs", "src/B.cs");
        session.SetVerifiedEarlier(new Dictionary<string, string> { ["src/A.cs"] = ContentIdentity.Of(PathOf("src/A.cs")) });
        File.WriteAllText(PathOf("src/A.cs"), "class Changed { int F() => 2; }");

        var act = () => CurrentCoverageEvidence.Format(session, changes, Root);

        act.Should().Throw<InvalidOperationException>().WithMessage("Coverage is missing for one or more changed production files.");
    }

    [Fact]
    public void Format_SaysNothingOfEarlierMessages_When_TheTestsExecuteEveryChangedFile()
    {
        var (session, changes) = arrange([report(classOf("src/A.cs", "<line number=\"1\" hits=\"3\" />"))], "src/A.cs");
        session.SetVerifiedEarlier(new Dictionary<string, string> { ["src/A.cs"] = ContentIdentity.Of(PathOf("src/A.cs")) });

        CurrentCoverageEvidence.Format(session, changes, Root).Should().NotContain("changedFilesVerifiedForEarlierMessages");
    }

    [Fact]
    public async Task Format_NamesOnlyTheFileThatWasNotExecuted_WhenAnotherOneDiffersOnlyInTheCaseOfItsPath()
    {
        await TestDirectory.CreateTwinsAsync(PathOf("src"), TestContext.Current.CancellationToken);
        var classes = classOf("src/Project/A.cs", "<line number=\"1\" hits=\"0\" />") + classOf("src/project/A.cs", "<line number=\"1\" hits=\"3\" />");
        var (session, changes) = arrange([report(classes)], "src/Project/A.cs", "src/project/A.cs");

        var act = () => CurrentCoverageEvidence.Format(session, changes, Root);

        act.Should().Throw<InvalidOperationException>()
            .WithMessage("The tests did not execute any line of the changed production files: src/Project/A.cs. Add tests that execute them.");
    }

    [Fact]
    public void Format_FollowsTheFileSystem_WhenGitWritesAFileInAnotherCaseThanTheReport()
    {
        const string otherCase = "SRC/a.cs";
        var (session, changes) = arrange([report(classOf("src/A.cs", "<line number=\"1\" hits=\"0\" />"))], "src/A.cs");
        changes = changes with { StagedDiff = $"diff --git a/{otherCase} b/{otherCase}\n" };
        session.SetTestCoverage(session.TestCoverage! with { Changes = changes });

        var act = () => CurrentCoverageEvidence.Format(session, changes, Root);

        // Git keeps the name under which a file was added, also after somebody gave the file on the disk another case.
        if (File.Exists(PathOf(otherCase)))
        {
            act.Should().Throw<InvalidOperationException>().WithMessage("The tests did not execute any line of the changed production files: src/A.cs.*");
        }
        else
        {
            act.Should().NotThrow();
        }
    }

    [Fact]
    public void Format_FollowsTheFileSystem_WhenAnEarlierMessageWroteAFileInAnotherCase()
    {
        const string otherCase = "SRC/a.cs";
        var (session, changes) = arrange([report(classOf("src/B.cs", "<line number=\"1\" hits=\"3\" />"))], "src/A.cs", "src/B.cs");
        session.SetVerifiedEarlier(new Dictionary<string, string> { [otherCase] = ContentIdentity.Of(PathOf("src/A.cs")) });

        var act = () => CurrentCoverageEvidence.Format(session, changes, Root);

        if (File.Exists(PathOf(otherCase)))
        {
            act.Should().NotThrow().Which.Should().Contain("\"changedFilesVerifiedForEarlierMessages\":[\"src/A.cs\"]");
        }
        else
        {
            act.Should().Throw<InvalidOperationException>().WithMessage("Coverage is missing for one or more changed production files.");
        }
    }

    [Fact]
    public async Task Format_ReturnsEvidenceWhen_CoverageUsesPhysicalPathOfLinkedWorkspace()
    {
        // The workspace is reached through a link, as a temporary directory below /var is on macOS,
        // while the coverage report names the physical location that the compiler recorded.
        var physical = PathOf("physical");
        var workspace = PathOf("workspace");
        Directory.CreateDirectory(Path.Combine(physical, "src"));
        await File.WriteAllTextAsync(Path.Combine(physical, "src", "A.cs"), "class Changed { int F() => 1; }", TestContext.Current.CancellationToken);
        if (OperatingSystem.IsWindows())
        {
            var junction = await new ProcessCommandRunner().RunAsync("cmd.exe", ["/c", "mklink", "/J", workspace, physical], Root, TestContext.Current.CancellationToken);
            junction.ExitCode.Should().Be(0, junction.Output);
        }
        else
        {
            Directory.CreateSymbolicLink(workspace, physical);
        }

        try
        {
            var changes = new ReviewChangeInput("diff --git a/src/A.cs b/src/A.cs\n", "", []);
            var session = new CodingSession();
            session.RecordTests(true, 1);
            var classes = "<class name=\"Changed\" filename=\"A.cs\"><lines><line number=\"1\" hits=\"1\" /></lines></class>";
            var recorded = PhysicalPath.Resolve(Path.Combine(physical, "src"));
            var xml = $"<coverage lines-valid=\"1\" lines-covered=\"1\" branches-valid=\"0\" branches-covered=\"0\"><sources><source>{recorded}</source></sources><packages><package><classes>{classes}</classes></package></packages></coverage>";
            session.SetTestCoverage(new CoverageEvidence(changes, [xml]));

            var evidence = CurrentCoverageEvidence.Format(session, changes, workspace);

            evidence.Should().Contain("filename=\\\"A.cs\\\"");
        }
        finally
        {
            Directory.Delete(workspace);
        }
    }

    [Fact]
    public void Format_ReturnsEvidenceWhen_WorkspaceDoesNotExist()
    {
        var changes = new ReviewChangeInput("diff --git a/src/A.cs b/src/A.cs\n", "", []);
        var session = new CodingSession();
        session.RecordTests(true, 1);
        session.SetTestCoverage(new CoverageEvidence(changes, [report(classOf("src/A.cs", "<line number=\"1\" hits=\"0\" />"))]));

        var evidence = CurrentCoverageEvidence.Format(session, changes, PathOf("removed"));

        evidence.Should().Contain("lines-valid").And.NotContain("src/A.cs");
    }

    private static string report(string classes) =>
        $"<coverage lines-valid=\"1\" lines-covered=\"1\" branches-valid=\"0\" branches-covered=\"0\"><packages><package><classes>{classes}</classes></package></packages></coverage>";

    private static string classOf(string file, string lines) =>
        $"<class name=\"Changed\" filename=\"{file}\"><lines>{lines}</lines></class>";

    private (CodingSession Session, ReviewChangeInput Changes) arrange(IReadOnlyList<string> reports, params string[] changedFiles)
    {
        Directory.CreateDirectory(PathOf("src"));
        foreach (var file in changedFiles)
        {
            File.WriteAllText(PathOf(file), "class Changed { int F() => 1; }");
        }

        // The files are revealed only by the staged Git diff, as when they are changed outside the agent tools.
        var changes = new ReviewChangeInput(string.Concat(changedFiles.Select(file => $"diff --git a/{file} b/{file}\n")), "", []);
        var session = new CodingSession();
        session.RecordTests(true, 1);
        session.SetTestCoverage(new CoverageEvidence(changes, reports));

        return (session, changes);
    }
}
