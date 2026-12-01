using MTPR.Agent.Core.Parsers;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Parsers;

public sealed class TestFailureParserTests : UnitTest
{
    private readonly TestFailureParser parser = new();

    [Fact]
    public void Parse_Should_ReadNameAndMessage_When_TestFailed()
    {
        var actual = parser.Parse(
            """
              Failed MyTests.Calculator.Adds [12 ms]
              Error Message:
               Assert.Equal() Failure
              Stack Trace:
                 at MyTests.Calculator.Adds() in Calculator.cs:line 10
            """);

        actual.Should().ContainSingle();
        actual[0].Name.Should().Be("MyTests.Calculator.Adds");
        actual[0].Message.Should().Be("Assert.Equal() Failure");
    }

    [Fact]
    public void Parse_Should_ReturnEmpty_When_NoTestFailed()
    {
        var actual = parser.Parse("Passed!  - Failed: 0, Passed: 3, Skipped: 0");

        actual.Should().BeEmpty();
    }

    [Fact]
    public void Parse_Should_Throw_When_OutputIsNull()
    {
        var act = () => parser.Parse(null!);

        act.Should().Throw<ArgumentNullException>();
    }
}
