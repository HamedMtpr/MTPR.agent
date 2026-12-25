using MTPR.Agent.Core.Parsers;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Parsers;

public sealed class ToolCallAttemptTests : UnitTest
{
    private static readonly string[] tools = ["read_file", "list_directory", "run_tests"];

    [Theory]
    [InlineData("<invoke name=\"list_directory\">\n<parameter name=\"path\">src</parameter>\n</invoke>", "list_directory")]
    [InlineData("<function_calls><invoke name='read_file'></invoke></function_calls>", "read_file")]
    [InlineData("<function=run_tests>{\"target\": \"tests\"}</function>", "run_tests")]
    [InlineData("<tool_call>\n{\"name\": \"read_file\", \"arguments\": {\"path\": \"README.md\"}}\n</tool_call>", "read_file")]
    [InlineData("[TOOL_CALLS] [{\"name\":\"run_tests\",\"arguments\":{}}]", "run_tests")]
    [InlineData("```json\n{ \"tool\": \"read_file\", \"path\": \"README.md\" }\n```", "read_file")]
    [InlineData("{\"type\": \"function\", \"function\": {\"name\": \"list_directory\"}}", "list_directory")]
    [InlineData("I will read it.\n\n{\"action\": \"read_file\", \"action_input\": \"README.md\"}", "read_file")]
    [InlineData("{\"tool_name\": \"run_tests\"}", "run_tests")]
    public void Find_Should_NameTheTool_ThatAReplyCallsInTheFormOfAnotherProtocol(string reply, string expected)
    {
        var actual = ToolCallAttempt.Find(reply, tools);

        actual!.DescribeAlone(native: false).Should().Be(
            $"The reply holds the tool '{expected}' in another form than a tool call, which cannot be read as a tool call, so nothing was executed. "
            + "To call a tool, write a fenced block named tool_call that contains a JSON object with the tool \"name\" and its \"arguments\". "
            + "A final answer holds no call of a tool.");
    }

    [Theory]
    [InlineData("```tool_code\nprint(default_api.read_file(path=\"README.md\"))\n```", "tool_code")]
    [InlineData("I will call it.\n  ``` Tool_Call\n{\"name\":\"read_file\"}\n```", "Tool_Call")]
    [InlineData("```tool_calls\n[]\n```", "tool_calls")]
    [InlineData("```function_call\n{}\n```", "function_call")]
    [InlineData("```tool_call {\"name\":\"read_file\"}```", "tool_call")]
    [InlineData("```tool_call\n{\"name\":\"read_file\"}", "tool_call")]
    public void Find_Should_NameTheBlock_ThatIsNoToolCallBlock(string reply, string expected)
    {
        var actual = ToolCallAttempt.Find(reply, tools);

        actual!.DescribeAlone(native: false).Should()
            .StartWith($"The reply holds a block named '{expected}', which cannot be read as a tool call, so nothing was executed. ");
    }

    [Theory]
    [InlineData("```tool_call\n{\"name\":\"read_file\"}\n```", "a block named 'tool_call'")]
    [InlineData("{\"name\": \"read_file\"}", "the tool 'read_file' in another form than a tool call")]
    public void DescribeAlone_Should_TellAModelThatWritesItsCallsAsText_ToUseTheToolCallingOfTheConversation(string reply, string found)
    {
        var actual = ToolCallAttempt.Find(reply, tools);

        // In the native form the block of the text protocol is a form that the agent does not read, as any other.
        actual!.DescribeAlone(native: true).Should().Be(
            $"The reply holds {found}, which cannot be read as a tool call, so nothing was executed. "
            + "To call a tool, call it through the tool calling of the conversation, not in the text of the reply. A final answer holds no call of a tool.");
    }

    [Fact]
    public void DescribeBesideCalls_Should_SayThatOnlyThisCallWasNotExecuted()
    {
        var actual = ToolCallAttempt.Find("<invoke name=\"run_tests\"></invoke>", tools);

        actual!.DescribeBesideCalls().Should().Be(
            "The reply also holds the tool 'run_tests' in another form than a tool call, which cannot be read as a tool call, so that call was not executed. "
            + "To call a tool, write a fenced block named tool_call that contains a JSON object with the tool \"name\" and its \"arguments\".");
    }

    [Theory]
    [InlineData("I read the rest.\n\n\n\n<\uff5cDSML\uff5c calls>\n<\uff5cDSML\uff5c invoke name=\"read_file\">\n</\uff5cDSML\uff5c invoke>", "I read the rest.")]
    [InlineData("First the tests.\n\n`Charge` has two:\r\n```json\r\n{\r\n  \"tool\": \"run_tests\"\r\n}\r\n```", "First the tests.\n\n`Charge` has two:")]
    [InlineData("I call it.\n  ```tool_code\nread_file()\n```\nThen I go on.", "I call it.")]
    [InlineData("[\n  {\n    \"type\": \"function\",\n    \"function\": {\n      \"name\": \"read_file\"\n    }\n  }\n]", "")]
    [InlineData("Now <invoke name=\"read_file\"></invoke>", "")]
    public void Find_Should_KeepWhatTheReplySays_BeforeTheCallBegins(string reply, string expected)
    {
        ToolCallAttempt.Find(reply, tools)!.Text.Should().Be(expected);
    }

    [Theory]
    [InlineData("The work is done. I read `README.md` with read_file and ran the tests with run_tests.")]
    [InlineData("```csharp\npublic string Name => name;\n```\nThe property is added.")]
    [InlineData("The method takes name=\"value\" pairs, and \"name\": \"Greeter\" is the default.")]
    [InlineData("<invoke name=\"delete_everything\"></invoke>")]
    [InlineData("The function of the tool is described in the README. See ```inline``` code.")]
    [InlineData("")]
    public void Find_Should_ReturnNull_ForAReplyThatCallsNoTool(string reply)
    {
        ToolCallAttempt.Find(reply, tools).Should().BeNull();
    }
}
