using System.Xml;
using MTPR.Agent.Core.Engineering;
using MTPR.Agent.Core.Paths;
using MTPR.Agent.Core.Runners;
using MTPR.Agent.Core.Tests.Repositories;
using MTPR.Agent.Core.Tests.TestDoubles;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Engineering;

public sealed class CoverageGapFinderTests : RepositoryTestBase
{
    [Fact]
    public void Find_Should_ListTheLinesThatWereNotExecuted()
    {
        WriteFile("src/Order.cs", "class Order { }");
        var report = CoverageReports.Report(CoverageReports.Class(
            "src/Order.cs",
            CoverageReports.Line(3, 1),
            CoverageReports.Line(5, 0),
            CoverageReports.Line(6, 0),
            CoverageReports.Line(9, 2),
            CoverageReports.Line(12, 0)));

        var actual = CoverageGapFinder.Find([report], Root);

        actual.Should().ContainSingle().Which.Should().BeEquivalentTo(new CoverageGap("src/Order.cs", 5, 3, ["5-6", "12"], []));
    }

    [Fact]
    public void Find_Should_JoinTheLinesAroundCodeThatCannotBeExecuted_IntoOneRange()
    {
        WriteFile("src/Order.cs", "class Order { }");
        var report = CoverageReports.Report(CoverageReports.Class("src/Order.cs", CoverageReports.Lines(0, 4, 5, 8, 20)));

        var actual = CoverageGapFinder.Find([report], Root);

        // Lines 6, 7 and 9 to 19 are braces, comments and declarations: nothing between the listed lines was executed.
        actual.Should().ContainSingle().Which.UncoveredRanges.Should().Equal("4-20");
    }

    [Fact]
    public void Find_Should_ListTheExecutedLinesWhoseConditionsWereOnlyPartlyTaken()
    {
        WriteFile("src/Order.cs", "class Order { }");
        var report = CoverageReports.Report(CoverageReports.Class(
            "src/Order.cs",
            CoverageReports.Condition(3, 4, "50% (1/2)"),
            CoverageReports.Condition(4, 4, "100% (2/2)"),
            CoverageReports.Condition(5, 0, "0% (0/2)"),
            CoverageReports.Line(6, 1)));

        var actual = CoverageGapFinder.Find([report], Root);

        actual.Should().ContainSingle().Which.Should().BeEquivalentTo(new CoverageGap("src/Order.cs", 4, 1, ["5"], [3]));
    }

    [Fact]
    public void Find_Should_ListTheLeastTestedFilesFirst_AndLeaveOutTheFilesWithoutAGap()
    {
        WriteFile("src/A.cs", "class A { }");
        WriteFile("src/B.cs", "class B { }");
        WriteFile("src/C.cs", "class C { }");
        WriteFile("src/D.cs", "class D { }");
        WriteFile("src/E.cs", "class E { }");
        var report = CoverageReports.Report(
            CoverageReports.Class("src/A.cs", CoverageReports.Lines(0, 1)),
            CoverageReports.Class("src/B.cs", CoverageReports.Lines(0, 1, 2, 3)),
            CoverageReports.Class("src/C.cs", CoverageReports.Lines(1, 1, 2, 3)),
            CoverageReports.Class("src/D.cs", CoverageReports.Lines(0, 1)),
            CoverageReports.Class("src/E.cs", CoverageReports.Condition(1, 1, "50% (1/2)")));

        var actual = CoverageGapFinder.Find([report], Root);

        actual.Select(gap => gap.Path).Should().Equal("src/B.cs", "src/A.cs", "src/D.cs", "src/E.cs");
    }

    [Fact]
    public void Find_Should_TreatALineAsExecuted_When_AnyClassOrAnyReportExecutedIt()
    {
        WriteFile("src/Order.cs", "class Order { }");
        var first = CoverageReports.Report(
            CoverageReports.Class("src/Order.cs", CoverageReports.Line(1, 0), CoverageReports.Line(2, 0), CoverageReports.Condition(3, 1, "50% (1/2)")),
            CoverageReports.Class("src/Order.cs", CoverageReports.Line(1, 1), CoverageReports.Line(7, 0)));
        var second = CoverageReports.Report(
            CoverageReports.Class("src/Order.cs", CoverageReports.Line(2, 0), CoverageReports.Condition(3, 1, "100% (2/2)"), CoverageReports.Line(7, 3), CoverageReports.Line(9, 0)));

        // What one report established is kept when a later report knows less about the line.
        var third = CoverageReports.Report(
            CoverageReports.Class("src/Order.cs", CoverageReports.Line(1, 0), CoverageReports.Condition(3, 0, "50% (1/2)"), CoverageReports.Line(7, 0)));

        var actual = CoverageGapFinder.Find([first, second, third], Root);

        actual.Should().ContainSingle().Which.Should().BeEquivalentTo(new CoverageGap("src/Order.cs", 5, 2, ["2", "9"], []));
    }

    [Fact]
    public void Find_Should_FindAFile_BelowASourceDirectoryOfTheReport_OrByItsFullPath()
    {
        WriteFile("src/App/Order.cs", "class Order { }");
        WriteFile("src/Lib/Money.cs", "class Money { }");
        WriteFile("Root.cs", "class Root { }");
        var report = CoverageReports.ReportWithSources(
            [PathOf("elsewhere"), PathOf(Path.Combine("src", "App")) + Path.DirectorySeparatorChar, "src/Lib"],
            CoverageReports.Class("Order.cs", CoverageReports.Lines(0, 1)),
            CoverageReports.Class("Money.cs", CoverageReports.Lines(0, 1, 2)),
            CoverageReports.Class(PathOf("Root.cs"), CoverageReports.Lines(0, 1, 2, 3)));

        var actual = CoverageGapFinder.Find([report], Root);

        actual.Select(gap => gap.Path).Should().Equal("Root.cs", "src/Lib/Money.cs", "src/App/Order.cs");
    }

    [Fact]
    public void Find_Should_LeaveOutWhatIsNotAFileOfTheWorkspace()
    {
        WriteFile("src/Order.cs", "class Order { }");
        var outside = Path.Combine(Path.GetTempPath(), $"mtpr-outside-{Guid.NewGuid():N}.cs");
        File.WriteAllText(outside, "class Outside { }");

        try
        {
            var report = CoverageReports.Report(
                CoverageReports.Class("src/Order.cs", CoverageReports.Lines(0, 1)),
                CoverageReports.Class("src/Removed.cs", CoverageReports.Lines(0, 1)),
                CoverageReports.Class("/_/src/Order.cs", CoverageReports.Lines(0, 1)),
                CoverageReports.Class(outside, CoverageReports.Lines(0, 1)),
                CoverageReports.Class(" ", CoverageReports.Lines(0, 1)),
                "<class name=\"NoFile\"><lines><line number=\"1\" hits=\"0\" /></lines></class>");

            var actual = CoverageGapFinder.Find([report], Root);

            actual.Select(gap => gap.Path).Should().Equal("src/Order.cs");
        }
        finally
        {
            File.Delete(outside);
        }
    }

    [Fact]
    public void Find_Should_IgnoreWhatItCannotRead_InAReport()
    {
        WriteFile("src/Order.cs", "class Order { }");
        WriteFile("src/Empty.cs", "class Empty { }");
        var report = "<coverage><packages><package><classes>"
            + "<class filename=\"src/Order.cs\"><lines>"
            + "<line hits=\"0\" /><line number=\"x\" hits=\"0\" /><line number=\"-2\" hits=\"0\" />"
            + "<line number=\"4\" /><line number=\"5\" hits=\"many\" /><line number=\"6\" hits=\"1\" />"
            + "</lines></class>"
            + "<class filename=\"src/Empty.cs\" />"
            + "</classes></package></packages></coverage>";

        var actual = CoverageGapFinder.Find([report], Root);

        // A line without a usable number is skipped; a line without usable hits was not executed.
        actual.Should().ContainSingle().Which.Should().BeEquivalentTo(new CoverageGap("src/Order.cs", 3, 2, ["4-5"], []));
    }

    [Fact]
    public async Task Find_Should_FindAFile_When_TheReportNamesThePhysicalPathOfALinkedWorkspace()
    {
        // The workspace is reached through a link, as a temporary directory below /var is on macOS,
        // while the coverage report names the physical location that the compiler recorded.
        var physical = PathOf("physical");
        var workspace = PathOf("workspace");
        WriteFile("physical/src/Order.cs", "class Order { }");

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
            var report = CoverageReports.ReportWithSources(
                [PhysicalPath.Resolve(Path.Combine(physical, "src"))],
                CoverageReports.Class("Order.cs", CoverageReports.Lines(0, 1)));

            var actual = CoverageGapFinder.Find([report], workspace);

            actual.Select(gap => gap.Path).Should().Equal("src/Order.cs");
        }
        finally
        {
            Directory.Delete(workspace);
        }
    }

    [Fact]
    public void Find_Should_FollowTheFileSystem_When_TwoReportsWriteAFileInAnotherCase()
    {
        const string otherCase = "SRC/order.cs";
        WriteFile("src/Order.cs", "class Order { }");
        var first = CoverageReports.Report(CoverageReports.Class("src/Order.cs", CoverageReports.Line(1, 0), CoverageReports.Line(2, 1)));
        var second = CoverageReports.Report(CoverageReports.Class(otherCase, CoverageReports.Line(1, 1), CoverageReports.Line(3, 0)));

        var actual = CoverageGapFinder.Find([first, second], Root);

        // Where the file system finds the file by both paths, the reports describe one file. Where it does not, the second path names no file.
        var expected = File.Exists(PathOf(otherCase))
            ? new CoverageGap("src/Order.cs", 3, 1, ["3"], [])
            : new CoverageGap("src/Order.cs", 2, 1, ["1"], []);
        actual.Should().ContainSingle().Which.Should().BeEquivalentTo(expected);
    }

    [Fact]
    public async Task Find_Should_KeepTwoFilesApart_WhenOnlyTheCaseOfTheirPathsDiffers()
    {
        await TestDirectory.CreateTwinsAsync(PathOf("src"), TestContext.Current.CancellationToken);
        WriteFile("src/Project/Order.cs", "class Order { }");
        WriteFile("src/project/Order.cs", "class Order { }");
        var report = CoverageReports.Report(
            CoverageReports.Class("src/Project/Order.cs", CoverageReports.Lines(0, 1, 2)),
            CoverageReports.Class("src/project/Order.cs", CoverageReports.Line(1, 1), CoverageReports.Line(2, 0)));

        var actual = CoverageGapFinder.Find([report], Root);

        actual.Should().BeEquivalentTo(
            [new CoverageGap("src/Project/Order.cs", 2, 2, ["1-2"], []), new CoverageGap("src/project/Order.cs", 2, 1, ["2"], [])]);
    }

    [Fact]
    public void Find_Should_ReturnNothing_When_ThereAreNoReports()
    {
        CoverageGapFinder.Find([], Root).Should().BeEmpty();
    }

    [Fact]
    public void Find_Should_Throw_When_AReportIsNotXml()
    {
        var act = () => CoverageGapFinder.Find(["not a report"], Root);

        act.Should().Throw<XmlException>();
    }
}
