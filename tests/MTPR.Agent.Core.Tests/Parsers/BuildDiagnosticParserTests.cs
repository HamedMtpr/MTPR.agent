using MTPR.Agent.Core.Models.Coding;
using MTPR.Agent.Core.Parsers;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Parsers;

public sealed class BuildDiagnosticParserTests : UnitTest
{
    private readonly BuildDiagnosticParser parser = new();

    [Fact]
    public void Parse_Should_ReadLocation_When_LineIsCompilerError()
    {
        var actual = parser.Parse(
            "/src/App/Program.cs(3,5): error CS1002: ; expected [/src/App/App.csproj]");

        actual.Should().ContainSingle();
        actual[0].File.Should().Be("/src/App/Program.cs");
        actual[0].Line.Should().Be(3);
        actual[0].Column.Should().Be(5);
        actual[0].Severity.Should().Be("error");
        actual[0].Code.Should().Be("CS1002");
        actual[0].Message.Should().Be("; expected");
    }

    [Fact]
    public void Parse_Should_ReadWarnings_When_LineIsWarning()
    {
        var actual = parser.Parse("Program.cs(1,1): warning CS0168: Variable is declared but never used");

        actual.Should().ContainSingle();
        actual[0].IsError.Should().BeFalse();
    }

    [Fact]
    public void Parse_Should_ReturnDistinctDiagnostics_When_OutputRepeatsLines()
    {
        var line = "Program.cs(1,1): error CS0103: The name 'x' does not exist";

        var actual = parser.Parse($"{line}\r\n{line}\r\n");

        actual.Should().ContainSingle();
    }

    [Fact]
    public void Parse_Should_ReturnEmpty_When_OutputHasNoDiagnostics()
    {
        var actual = parser.Parse("Build succeeded.");

        actual.Should().BeEmpty();
    }

    [Fact]
    public void Parse_Should_Throw_When_OutputIsNull()
    {
        var act = () => parser.Parse(null!);

        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void Parse_Should_UseZeroColumn_When_LocationHasOnlyLine()
    {
        var actual = parser.Parse("Program.cs(7): error CS0103: Name missing");

        actual.Should().ContainSingle();
        actual[0].Line.Should().Be(7);
        actual[0].Column.Should().Be(0);
    }

    [Fact]
    public void ToString_Should_OmitLocation_When_LineIsZero()
    {
        var actual = new BuildDiagnostic("MSBUILD", 0, 0, "error", "MSB1009", "Missing project");

        actual.ToString().Should().Be("MSBUILD: error MSB1009: Missing project");
        actual.IsError.Should().BeTrue();
    }

    [Fact]
    public void ToString_Should_IncludeLocation_When_LineIsPositive()
    {
        var actual = new BuildDiagnostic("A.cs", 3, 4, "warning", "CS0168", "Unused");

        actual.ToString().Should().Be("A.cs(3,4): warning CS0168: Unused");
        actual.IsError.Should().BeFalse();
    }
}
