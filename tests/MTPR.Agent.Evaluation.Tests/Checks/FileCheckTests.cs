using MTPR.Agent.Evaluation.Checks;

namespace MTPR.Agent.Evaluation.Tests.Checks;

public sealed class FileCheckTests : CheckTest
{
    [Fact]
    public async Task Check_Should_Pass_WhenTheFileHasTheExpectedContent()
    {
        WriteWorkspace("src/Invoice.cs", "class Invoice\r\n{\r\n    decimal Total() => TaxRates.RateOf(country);\r\n}\r\n");

        // The check is written with line feeds, whatever the line ends of the file are.
        FileCheck check = new() { Path = "src/Invoice.cs", Contains = ["class Invoice\n{", "TaxRates.RateOf"], Lacks = ["0.19m"] };

        var actual = await check.RunAsync(ContextOf(), Token);

        actual.Should().Be(new CheckOutcome("file src/Invoice.cs", true, "The file 'src/Invoice.cs' has the expected content."));
    }

    [Fact]
    public async Task Check_Should_NameWhatTheFileDoesNotContain()
    {
        WriteWorkspace("src/Invoice.cs", "class Invoice;");

        FileCheck check = new() { Name = "the invoice", Path = "src/Invoice.cs", Contains = ["Invoice", "TaxRates", "RateOf"] };

        var actual = await check.RunAsync(ContextOf(), Token);

        actual.Should().Be(new CheckOutcome("the invoice", false, "The file 'src/Invoice.cs' does not contain 'TaxRates', 'RateOf'."));
    }

    [Fact]
    public async Task Check_Should_NameWhatTheFileStillContains()
    {
        WriteWorkspace("src/Invoice.cs", "rate = 0.19m;");

        FileCheck check = new() { Path = "src/Invoice.cs", Contains = ["rate"], Lacks = ["0.19m", "0.20m"] };

        var actual = await check.RunAsync(ContextOf(), Token);

        actual.Should().Be(new CheckOutcome("file src/Invoice.cs", false, "The file 'src/Invoice.cs' still contains '0.19m'."));
    }

    [Fact]
    public async Task Check_Should_Fail_WhenTheFileIsMissing()
    {
        FileCheck check = new() { Path = "src/TaxRates.cs" };

        var actual = await check.RunAsync(ContextOf(), Token);

        actual.Should().Be(new CheckOutcome("file src/TaxRates.cs", false, "The file 'src/TaxRates.cs' does not exist."));
    }

    [Fact]
    public async Task Check_Should_ExpectThatAFileDoesNotExist()
    {
        WriteWorkspace("src/Old.cs", "class Old;");

        FileCheck gone = new() { Path = "src/Gone.cs", Exists = false };
        FileCheck old = new() { Path = "src/Old.cs", Exists = false };

        (await gone.RunAsync(ContextOf(), Token)).Should().Be(new CheckOutcome("file src/Gone.cs", true, "The file 'src/Gone.cs' does not exist."));
        (await old.RunAsync(ContextOf(), Token)).Should().Be(
            new CheckOutcome("file src/Old.cs", false, "The file 'src/Old.cs' exists, and the check expects that it does not."));
    }

    [Fact]
    public void Problem_Should_BeReported_ForAPathThatIsNotInsideTheWorkspace()
    {
        const string problem = "needs the path of a file, relative to the workspace.";

        new FileCheck().Problem(Scenario).Should().Be(problem);
        new FileCheck { Path = Path.GetFullPath("Invoice.cs") }.Problem(Scenario).Should().Be(problem);
        new FileCheck { Path = "src/Invoice.cs" }.Problem(Scenario).Should().BeNull();
    }

    [Fact]
    public void Problem_Should_BeReported_ForTheContentOfAFileThatMustNotExist()
    {
        const string problem = "expects a content of a file that must not exist.";

        new FileCheck { Path = "a.txt", Exists = false, Contains = ["a"] }.Problem(Scenario).Should().Be(problem);
        new FileCheck { Path = "a.txt", Exists = false, Lacks = ["a"] }.Problem(Scenario).Should().Be(problem);
        new FileCheck { Path = "a.txt", Exists = false }.Problem(Scenario).Should().BeNull();
    }
}
