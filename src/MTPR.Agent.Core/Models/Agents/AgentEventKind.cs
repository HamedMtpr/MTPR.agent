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

    /// <summary>An extension was started and its capabilities are available.</summary>
    ExtensionActivated,

    /// <summary>An extension was stopped.</summary>
    ExtensionDeactivated,

    /// <summary>An extension was not started because the configuration disables it.</summary>
    ExtensionDisabled,

    /// <summary>An extension, or one of its contributions, was rejected or failed.</summary>
    ExtensionFailed,

    /// <summary>A contribution of an extension was limited.</summary>
    ExtensionWarning,

    /// <summary>Extensions provided context for the instructions of a run.</summary>
    ExtensionContextProvided,
}
