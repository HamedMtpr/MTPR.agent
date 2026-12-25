using MTPR.Agent.Evaluation.Results;
using MTPR.Agent.ProviderSimulator.Models;

namespace MTPR.Agent.Evaluation.Tests.Scenarios;

/// <summary>
/// Every scenario of the repository with its sample in the native form of the tool calls. The samples are scripts in the text form,
/// and the provider simulator delivers their calls as calls of the protocol of the provider, so one sample serves both forms.
/// </summary>
[Trait("Category", "EndToEnd")]
public sealed class NativeSampleRunTests : ScenarioReplayTest
{
    public static TheoryData<string> SampleScenarios =>
    [
        "answer-question",
        "add-feature",
        "fix-bug",
        "refactor",
        "generate-tests",
        "change-several-files",
        "use-knowledge",
        "denied-call",
        "continued-task",
        "conversation-questions",
        "conversation-changes",
    ];

    [Theory]
    [MemberData(nameof(SampleScenarios))]
    [Trait("Category", "RealDotnet")]
    public async Task Sample_Should_PassItsScenario_InTheNativeForm(string scenario)
    {
        var settings = Write("native.json", """{ "toolCalls": "native" }""");

        var actual = await RunNativeSampleAsync(scenario, settings);

        actual.ToolCalls.Should().Be("native");
        actual.Usage.FallbacksToText.Should().Be(0);

        // The results of the calls went back as messages of their own, bound to their calls.
        ExchangesOf(scenario).SelectMany(exchange => exchange.Added).Should().Contain(message => message.Role == ConversationMessage.Tool);
    }

    [Fact]
    public async Task RecordingOfANativeRun_Should_ReplayInTheNativeForm_WhateverTheSettingsChoose()
    {
        var native = Write("native.json", """{ "toolCalls": "native" }""");
        var text = Write("text.json", """{ "toolCalls": "text" }""");

        await RunNativeSampleAsync("answer-question", native);

        var recorded = PathOf("runs", "answer-question", "recording.json");
        var replayed = await RunRecordingAsync("answer-question", recorded, PathOf("replays"), "--settings", text);

        replayed.Code.Should().Be(0, replayed.Output + replayed.Error);

        // A recording keeps the form of its run, so the requests of the replay are the recorded ones.
        var result = RunResult.Load(PathOf("replays", "answer-question", "result.json"));

        result.ToolCalls.Should().Be("native");
        result.Passed.Should().BeTrue();
    }

    private async Task<RunResult> RunNativeSampleAsync(string scenario, string settings)
    {
        var actual = await RunRecordingAsync(scenario, Path.GetFullPath(Path.Combine(RepositoryScenarios, "..", "samples")), null, "--settings", settings);

        actual.Code.Should().Be(0, actual.Output + actual.Error);

        var result = ResultOf(scenario);

        result.Passed.Should().BeTrue(actual.Output);
        result.Usage.UnreadableToolCalls.Should().Be(0);
        result.Usage.RejectedAnswers.Should().Be(0);

        return result;
    }
}
