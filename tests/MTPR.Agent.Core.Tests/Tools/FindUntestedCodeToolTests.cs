using System.Text.Json;
using MTPR.Agent.Core.Exceptions;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Models.Coding;
using MTPR.Agent.Core.Tests.Repositories;
using MTPR.Agent.Core.Tests.TestDoubles;
using MTPR.Agent.Core.Tools;

namespace MTPR.Agent.Core.Tests.Tools;

public sealed class FindUntestedCodeToolTests : RepositoryTestBase
{
    private readonly CodingSession session = new();

    [Fact]
    public async Task ExecuteAsync_Should_ListTheUntestedCodeOfEveryFile()
    {
        WriteFile("src/Shop/Order.cs", "class Order { }");
        WriteFile("src/Shop/Money.cs", "class Money { }");
        cover(
            CoverageReports.Class("src/Shop/Money.cs", CoverageReports.Line(2, 1), CoverageReports.Condition(4, 1, "50% (1/2)")),
            CoverageReports.Class(
                "src/Shop/Order.cs",
                CoverageReports.Line(3, 1),
                CoverageReports.Line(5, 0),
                CoverageReports.Line(6, 0),
                CoverageReports.Condition(8, 2, "75% (3/4)"),
                CoverageReports.Line(11, 0)));

        var actual = await execute("{}");

        actual.Status.Should().Be(ToolStatus.Succeeded);
        actual.Content.ReplaceLineEndings("\n").Should().Be(
            """
            src/Shop/Order.cs: 3 of 5 lines not executed
                not executed: 5-6, 11
                conditions partly taken: 8
            src/Shop/Money.cs: 0 of 2 lines not executed
                conditions partly taken: 4
            """.ReplaceLineEndings("\n"));
    }

    [Theory]
    [InlineData("src/Shop/Order.cs", 1)]
    [InlineData("src/Shop", 2)]
    [InlineData("src/Shop/", 2)]
    [InlineData("src/Sho", 0)]
    [InlineData("src", 3)]
    [InlineData(".", 3)]
    public async Task ExecuteAsync_Should_ListOnlyTheFilesBelowThePath(string path, int expected)
    {
        WriteFile("src/Shop/Order.cs", "class Order { }");
        WriteFile("src/Shop/Money.cs", "class Money { }");
        WriteFile("src/Billing/Invoice.cs", "class Invoice { }");
        cover(
            CoverageReports.Class("src/Shop/Order.cs", CoverageReports.Lines(0, 1)),
            CoverageReports.Class("src/Shop/Money.cs", CoverageReports.Lines(0, 1)),
            CoverageReports.Class("src/Billing/Invoice.cs", CoverageReports.Lines(0, 1)));

        var actual = await execute(JsonSerializer.Serialize(new { path }));

        headers(actual).Should().HaveCount(expected);
    }

    [Fact]
    public async Task ExecuteAsync_Should_FollowTheFileSystem_When_ThePathIsWrittenInAnotherCase()
    {
        WriteFile("src/Shop/Order.cs", "class Order { }");
        cover(CoverageReports.Class("src/Shop/Order.cs", CoverageReports.Lines(0, 1)));

        var actual = await execute("""{ "path": "SRC/shop/order.cs" }""");

        headers(actual).Should().HaveCount(File.Exists(PathOf("SRC/shop/order.cs")) ? 1 : 0);
    }

    [Fact]
    public async Task ExecuteAsync_Should_LeaveOutTestCode()
    {
        WriteFile("src/Order.cs", "class Order { }");
        WriteFile("tests/Shop.Tests/OrderTests.cs", "class OrderTests { }");
        cover(
            CoverageReports.Class("tests/Shop.Tests/OrderTests.cs", CoverageReports.Lines(0, 1, 2)),
            CoverageReports.Class("src/Order.cs", CoverageReports.Lines(0, 1)));

        var actual = await execute("{}");

        headers(actual).Should().Equal("src/Order.cs: 1 of 1 lines not executed");
    }

    [Fact]
    public async Task ExecuteAsync_Should_ShowTheFirstFilesAndCountTheRest_When_ThereAreTooMany()
    {
        var classes = Enumerable.Range(1, 33).Select(index => $"src/File{index:00}.cs").ToList();
        classes.ForEach(file => WriteFile(file, "class File { }"));
        cover([.. classes.Select(file => CoverageReports.Class(file, CoverageReports.Lines(0, 1)))]);

        var actual = await execute("{}");

        headers(actual).Should().HaveCount(30);
        actual.Content.Should().EndWith("(3 more files; narrow the path.)");
    }

    [Fact]
    public async Task ExecuteAsync_Should_ShowTheFirstRangesAndCountTheRest_When_AFileHasTooMany()
    {
        WriteFile("src/Order.cs", "class Order { }");
        cover(CoverageReports.Class(
            "src/Order.cs",
            [.. Enumerable.Range(1, 14).SelectMany(index => new[] { CoverageReports.Line(index * 2, 0), CoverageReports.Line(index * 2 + 1, 1) })]));

        var actual = await execute("{}");

        actual.Content.ReplaceLineEndings("\n").Should().Be(
            "src/Order.cs: 14 of 28 lines not executed\n    not executed: 2, 4, 6, 8, 10, 12, 14, 16, 18, 20, 22, 24 and 2 more");
    }

    [Fact]
    public async Task ExecuteAsync_Should_SayThatEverythingWasExecuted_When_ThereIsNoGap()
    {
        WriteFile("src/Order.cs", "class Order { }");
        cover(CoverageReports.Class("src/Order.cs", CoverageReports.Lines(1, 1, 2)));

        var actual = await execute("{}");

        actual.Status.Should().Be(ToolStatus.Succeeded);
        actual.Content.Should().Be("The last test run executed every line and every condition of the code that it measured here.");
    }

    [Fact]
    public async Task ExecuteAsync_Should_Fail_When_NoTestRunMeasuredTheCurrentCode()
    {
        var actual = await execute("{}");

        actual.Status.Should().Be(ToolStatus.Failed);
        actual.Content.Should().StartWith("No coverage of the current code is known. Run every test with run_tests, without a filter");
    }

    [Fact]
    public async Task ExecuteAsync_Should_Fail_When_TheTestRunLeftNoReport()
    {
        session.SetTestCoverage(new CoverageEvidence(new ReviewChangeInput(string.Empty, string.Empty, []), []));

        var actual = await execute("{}");

        actual.Status.Should().Be(ToolStatus.Failed);
        actual.Content.Should().StartWith("No coverage of the current code is known.");
    }

    [Fact]
    public async Task ExecuteAsync_Should_Fail_When_TheCodeChangedAfterTheTestRun()
    {
        WriteFile("src/Order.cs", "class Order { }");
        cover(CoverageReports.Class("src/Order.cs", CoverageReports.Lines(0, 1)));
        session.RecordChange("src/Order.cs");

        var actual = await execute("{}");

        actual.Status.Should().Be(ToolStatus.Failed);
    }

    [Fact]
    public async Task ExecuteAsync_Should_Fail_When_AReportCannotBeRead()
    {
        session.SetTestCoverage(new CoverageEvidence(new ReviewChangeInput(string.Empty, string.Empty, []), ["<coverage>"]));

        var actual = await execute("{}");

        actual.Status.Should().Be(ToolStatus.Failed);
        actual.Content.Should().StartWith("A coverage report of the last test run cannot be read: ");
    }

    [Fact]
    public async Task ExecuteAsync_Should_Throw_When_PathIsOutsideTheWorkspace()
    {
        var act = () => execute("""{ "path": "../elsewhere" }""");

        await act.Should().ThrowAsync<PolicyViolationException>();
    }

    [Fact]
    public void Definition_Should_NameTheTool()
    {
        new FindUntestedCodeTool(session, PathPolicy, Root).Definition.Name.Should().Be("find_untested_code");
    }

    private void cover(params string[] classes) =>
        session.SetTestCoverage(new CoverageEvidence(new ReviewChangeInput(string.Empty, string.Empty, []), [CoverageReports.Report(classes)]));

    private Task<ToolResult> execute(string arguments) =>
        new FindUntestedCodeTool(session, PathPolicy, Root)
            .ExecuteAsync(CreateCall("find_untested_code", arguments), TestContext.Current.CancellationToken);

    private static IEnumerable<string> headers(ToolResult result) =>
        result.Content.ReplaceLineEndings("\n").Split('\n').Where(line => line.Contains(" lines not executed", StringComparison.Ordinal));
}
