using System.Text.Json;
using MTPR.Agent.Core.Models.Agents;
using MTPR.Agent.Evaluation.Running;

namespace MTPR.Agent.Evaluation.Tests.Running;

public sealed class EventRecorderTests : EvaluationTest
{
    [Fact]
    public void Recorder_Should_KeepEveryEvent_ShowWhatTheAgentDoes_AndCountTheAnswersThatTheAgentCouldNotUse()
    {
        var path = PathOf("events.jsonl");
        using StringWriter output = new();

        using (EventRecorder recorder = new(path, output, "sample"))
        {
            recorder.Log(new(AgentEventKind.RunStarted, 0, "Add a farewell.\nAdd a test."));
            recorder.Log(new(AgentEventKind.ModelRequested, 1, "2 messages"));
            recorder.Log(new(AgentEventKind.ModelResponded, 1, "Finish reason: Stop"));
            recorder.Log(new(AgentEventKind.Warning, 1, "Tool call is not valid JSON: 'n' is an invalid start of a property name."));
            recorder.Log(new(AgentEventKind.Warning, 1, "Tool call must be a JSON object with a string 'name'."));
            recorder.Log(new(AgentEventKind.ModelCommented, 2, "I write the file."));
            recorder.Log(new(AgentEventKind.ToolStarted, 2, "write_file (call-2-1)"));
            recorder.Log(new(AgentEventKind.ToolCompleted, 2, "write_file (call-2-1): Succeeded")
            {
                Counts = new(2, 0, 1, 0),
                Call = new("call-2-1", "write_file", JsonElement.Parse("{}")),
            });
            recorder.Log(new(AgentEventKind.Warning, 3, "The task is not complete yet. Fix the following before the final answer:\n- The build must pass after the last change (current state: NotRun)."));
            recorder.Log(new(AgentEventKind.RunCompleted, 12, new string('x', 250)));

            // The loop warns about a tool call that it cannot read and about an answer that it does not accept as final.
            recorder.UnreadableToolCalls.Should().Be(2);
            recorder.RejectedAnswers.Should().Be(1);
            recorder.FallbacksToText.Should().Be(0);
        }

        // The file holds every event, one on a line.
        var events = JsonLinesOf(path);

        events.Should().HaveCount(10);
        events.Select(entry => entry.GetProperty("kind").GetString()).Should().StartWith(["run-started", "model-requested", "model-responded", "warning"]);
        events[0].GetRawText().Should().Be("""{"kind":"run-started","iteration":0,"message":"Add a farewell.\nAdd a test."}""");

        // What the run counted so far, and what a call is about, is for who shows the run while it works, and does not belong in the file.
        events[5].GetRawText().Should().Be("""{"kind":"model-commented","iteration":2,"message":"I write the file."}""");
        events[7].GetRawText().Should().Be("""{"kind":"tool-completed","iteration":2,"message":"write_file (call-2-1): Succeeded"}""");

        // The output shows one line for every event that says something, with the name of the run in front.
        output.ToString().ReplaceLineEndings("\n").Should().Be(
            "[sample]   0 RunStarted: Add a farewell. Add a test.\n"
            + "[sample]   1 Warning: Tool call is not valid JSON: 'n' is an invalid start of a property name.\n"
            + "[sample]   1 Warning: Tool call must be a JSON object with a string 'name'.\n"
            + "[sample]   2 ToolCompleted: write_file (call-2-1): Succeeded\n"
            + "[sample]   3 Warning: The task is not complete yet. Fix the following before the final answer: - The build must pass after the last change (current state: NotRun).\n"
            + $"[sample]  12 RunCompleted: {new string('x', 200)}...\n");
    }

    [Fact]
    public void Recorder_Should_CountTheRunsThatWentOnWithTheTextProtocol()
    {
        using EventRecorder recorder = new(PathOf("events.jsonl"), TextWriter.Null, "sample");

        recorder.Log(new(AgentEventKind.NativeToolsRefused, 1, "The service refused the tools of the request. The run goes on with the text protocol."));

        recorder.FallbacksToText.Should().Be(1);
        recorder.UnreadableToolCalls.Should().Be(0);
    }

    [Fact]
    public void Recorder_Should_AddToTheEventsOfAnEarlierRunOfTheTask()
    {
        var path = PathOf("events.jsonl");

        using (EventRecorder first = new(path, TextWriter.Null, "sample"))
        {
            first.Log(new(AgentEventKind.RunStarted, 0, "The task."));
        }

        using (EventRecorder second = new(path, TextWriter.Null, "sample"))
        {
            second.Log(new(AgentEventKind.TaskResumed, 0, "The task is continued."));
        }

        JsonLinesOf(path).Select(entry => entry.GetProperty("kind").GetString()).Should().Equal("run-started", "task-resumed");
    }
}
