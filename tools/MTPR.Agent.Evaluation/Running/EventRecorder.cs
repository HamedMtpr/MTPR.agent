using System.Text;
using System.Text.Json;
using MTPR.Agent.Core.Abstractions.Agents;
using MTPR.Agent.Core.Models.Agents;

namespace MTPR.Agent.Evaluation.Running;

/// <summary>
/// Receives the execution log of a run: it keeps every event in a file, shows what the agent does while it runs,
/// and counts the answers of the model that the agent could not use as they were.
/// </summary>
internal sealed class EventRecorder : IAgentLogger, IDisposable
{
    private const string rejectedAnswer = "The task is not complete yet.";
    private const int longestMessage = 200;

    // An event for every model call and every start of a tool says nothing that the events after them do not say. What the model writes beside
    // its calls is in the file.
    private static readonly AgentEventKind[] quiet =
        [AgentEventKind.ModelRequested, AgentEventKind.ModelResponded, AgentEventKind.ToolStarted, AgentEventKind.ModelCommented];

    private readonly Lock gate = new();
    private readonly StreamWriter file;
    private readonly TextWriter output;
    private readonly string run;

    /// <summary>
    /// Initializes a recorder.
    /// </summary>
    /// <param name="path">The file that keeps the events, one JSON object per line.</param>
    /// <param name="output">Shows the events to whoever watches the run.</param>
    /// <param name="run">The name of the run, which every line of the output starts with.</param>
    public EventRecorder(string path, TextWriter output, string run)
    {
        file = new(path, append: true, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false)) { NewLine = "\n" };
        this.output = output;
        this.run = run;
    }

    /// <summary>
    /// Gets the number of tool calls that the agent could not read: a block that is not JSON, or that names no tool.
    /// </summary>
    public int UnreadableToolCalls { get; private set; }

    /// <summary>
    /// Gets the number of answers without a tool call that the agent did not accept as the final answer, because the task was not complete.
    /// A tool call in a form that the agent does not know shows up here.
    /// </summary>
    public int RejectedAnswers { get; private set; }

    /// <summary>
    /// Gets the number of runs that went on with the text protocol, because the service refused the tools of their first request.
    /// </summary>
    public int FallbacksToText { get; private set; }

    /// <inheritdoc />
    public void Log(AgentEvent agentEvent)
    {
        ArgumentNullException.ThrowIfNull(agentEvent);

        lock (gate)
        {
            // The counts and the call of an event serve who shows a run while it works. The results of a run come from its audit log and its
            // recording, and the file stays the same whether the run works in this process or in a service.
            file.WriteLine(JsonSerializer.Serialize(agentEvent with { Counts = null, Call = null }, EvaluationJson.Compact));
            file.Flush();

            if (agentEvent.Kind == AgentEventKind.NativeToolsRefused)
            {
                FallbacksToText++;
            }

            if (agentEvent.Kind == AgentEventKind.Warning)
            {
                // The loop warns about two things: an answer that it does not accept as final, and a tool call that it cannot read.
                if (agentEvent.Message.StartsWith(rejectedAnswer, StringComparison.Ordinal))
                {
                    RejectedAnswers++;
                }
                else
                {
                    UnreadableToolCalls++;
                }
            }

            if (!quiet.Contains(agentEvent.Kind))
            {
                output.WriteLine($"[{run}] {agentEvent.Iteration,3} {agentEvent.Kind}: {Texts.Shorten(agentEvent.Message, longestMessage)}");
            }
        }
    }

    /// <summary>
    /// Closes the file of the events.
    /// </summary>
    public void Dispose() => file.Dispose();
}
