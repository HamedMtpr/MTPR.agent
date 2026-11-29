namespace MTPR.Agent.Core.Models.Agents;

/// <summary>
/// Kind of event recorded while the agent runs.
/// </summary>
public enum AgentEventKind
{
    /// <summary>The run started.</summary>
    RunStarted,

    /// <summary>A request is about to be sent to the language model.</summary>
    ModelRequested,

    /// <summary>The language model answered.</summary>
    ModelResponded,

    /// <summary>A tool is about to be invoked.</summary>
    ToolStarted,

    /// <summary>A tool finished.</summary>
    ToolCompleted,

    /// <summary>The language model produced a response that could not be used as is.</summary>
    Warning,

    /// <summary>The run ended.</summary>
    RunCompleted,
}
