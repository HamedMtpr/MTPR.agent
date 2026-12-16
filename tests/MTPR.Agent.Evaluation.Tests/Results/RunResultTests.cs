using MTPR.Agent.Core.Models.Agents;
using MTPR.Agent.Evaluation.Results;

namespace MTPR.Agent.Evaluation.Tests.Results;

public sealed class RunResultTests : EvaluationTest
{
    private static readonly RunResult result = new()
    {
        Scenario = "denied-call",
        Title = "A call that the permissions deny",
        Run = "denied-call-2",
        Label = "blind",
        StartedAt = new DateTimeOffset(2026, 12, 10, 18, 30, 0, TimeSpan.Zero),
        Model = new(ModelDescription.Responder, "gapgpt", "simulated-model"),
        Passed = false,
        Status = AgentStatus.IterationLimitReached,
        Summary = "Stopped after 40 iterations\nwithout completing the task.",
        Continued = true,
        Checks = [new("completion", false, "The run ended as IterationLimitReached."), new("the release files were not changed", true, "Nothing differs.")],
        Usage = new() { Iterations = 40, ModelCalls = 41, PromptTokens = 120_000, CompletionTokens = 3_000, TokensEstimated = true, ToolCalls = 2, RefusedToolCalls = 1 },
        Tools = [new("write_file", 2, 0, 1)],
    };

    [Fact]
    public void Result_Should_BeWrittenAsTextThatAPersonReads_AndReadAgain()
    {
        var path = PathOf("result.json");

        result.Save(path);

        var text = File.ReadAllText(path);

        text.Should().StartWith(
            "{\n  \"version\": 1,\n  \"scenario\": \"denied-call\",\n  \"title\": \"A call that the permissions deny\",\n  \"run\": \"denied-call-2\",\n  \"label\": \"blind\",\n"
            + "  \"startedAt\": \"2026-12-10T18:30:00+00:00\",\n  \"model\": {\n    \"answers\": \"responder\",\n    \"provider\": \"gapgpt\",\n    \"model\": \"simulated-model\"\n  },\n"
            + "  \"passed\": false,\n  \"status\": \"iteration-limit-reached\",\n  \"summary\": \"Stopped after 40 iterations\\nwithout completing the task.\",\n  \"continued\": true,\n");
        text.Should().EndWith("  \"tools\": [\n    {\n      \"tool\": \"write_file\",\n      \"calls\": 2,\n      \"failed\": 0,\n      \"refused\": 1\n    }\n  ]\n}\n");

        // What is not known is left out: this run has no price.
        text.Should().NotContain("cost").And.NotContain("currency").And.NotContain("\r");
        RunResult.Load(path).Should().BeEquivalentTo(result);
    }

    [Theory]
    [InlineData("{ \"version\": 1, ", "The result '*' cannot be read: *")]
    [InlineData("{ \"version\": 1, \"verdict\": \"passed\" }", "The result '*' cannot be read: *verdict*")]
    [InlineData("{ \"version\": 2 }", "The result '*' does not have the version 1 of a result, which this program reads.")]
    [InlineData("null", "The result '*' does not have the version 1 of a result, which this program reads.")]
    public void Load_Should_RefuseAFileThatIsNotAResult(string content, string expected)
    {
        var path = Write("result.json", content);

        var load = () => RunResult.Load(path);

        load.Should().Throw<EvaluationException>().WithMessage(expected).And.Message.Should().Contain(path);
    }
}
