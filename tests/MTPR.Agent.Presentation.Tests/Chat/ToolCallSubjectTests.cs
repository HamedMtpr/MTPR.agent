using System.Text.Json;
using MTPR.Agent.Presentation.Chat;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Presentation.Tests.Chat;

public sealed class ToolCallSubjectTests : UnitTest
{
    [Theory]
    [InlineData("""{"path":"src/Greeter.cs"}""", "src/Greeter.cs")]
    [InlineData("""{"path":"src/Greeter.cs","content":"public class Greeter;"}""", "src/Greeter.cs")]
    [InlineData("""{"path":"src","query":"Greeting"}""", "Greeting")]
    [InlineData("""{"path":"src","name":"Greeter"}""", "Greeter")]
    [InlineData("""{"path":"src/Sample.csproj","name":"Serilog","version":"4.0.0"}""", "Serilog 4.0.0")]
    [InlineData("""{"target":"tests/Sample.Tests","filter":"Name~Greet"}""", "tests/Sample.Tests Name~Greet")]
    [InlineData("""{"target":"tests/Sample.Tests","filter":" "}""", "tests/Sample.Tests")]
    [InlineData("""{"command":"dotnet format"}""", "dotnet format")]
    [InlineData("""{"title":"Greetings","content":"The sample greets in English."}""", "Greetings")]
    [InlineData("""{"source":"a.cs","destination":"b.cs"}""", "a.cs \u2192 b.cs")]
    [InlineData("""{"source":"a.cs"}""", "a.cs")]
    [InlineData("""{"operation":"diff","paths":["a.cs","b.cs"],"revision":"HEAD~1"}""", "diff HEAD~1 a.cs, b.cs")]
    [InlineData("""{"operation":"status"}""", "status")]
    public void Of_Should_NameWhatTheCallIsAbout(string arguments, string expected) => subjectOf(arguments).Should().Be(expected);

    [Theory]
    [InlineData("""{"topic":"greetings","count":3}""", "greetings")]
    [InlineData("""{"steps":[{"description":"Read the class"}],"all":true}""", "")]
    [InlineData("""{"path":"first","path":"second"}""", "first")]
    [InlineData("{}", "")]
    [InlineData("\"read the file\"", "read the file")]
    [InlineData("[1,2]", "[1,2]")]
    public void Of_Should_SayWhatItCan_WhenTheModelCallsAToolInAnotherWay(string arguments, string expected) =>
        subjectOf(arguments).Should().Be(expected);

    [Fact]
    public void Of_Should_StayInOneLine()
    {
        subjectOf("""{"notes":"\n  The build works.\nThe tests do not.\n"}""").Should().Be("The build works.");
        subjectOf($$"""{"command":"{{new string('x', 200)}}"}""").Should().Be(new string('x', 120) + "...");
    }

    private static string subjectOf(string arguments) => ToolCallSubject.Of(JsonSerializer.Deserialize<JsonElement>(arguments));
}
