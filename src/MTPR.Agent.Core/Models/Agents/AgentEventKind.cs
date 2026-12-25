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

    /// <summary>The knowledge of the workspace provided context for the instructions of a run.</summary>
    KnowledgeContextProvided,

    /// <summary>The context of the workspace knowledge was limited.</summary>
    KnowledgeWarning,

    /// <summary>A source of workspace knowledge, or the memory of the agent, failed and was skipped.</summary>
    KnowledgeFailed,

    /// <summary>The outcome of a run was stored in the memory of the agent.</summary>
    MemoryStored,

    /// <summary>Earlier messages of the conversation were shortened to keep a long run within its limit.</summary>
    ConversationCompacted,

    /// <summary>The state of a task was saved, so that the task can be continued later.</summary>
    CheckpointSaved,

    /// <summary>The state of a task could not be saved.</summary>
    CheckpointFailed,

    /// <summary>An engineering task started.</summary>
    TaskStarted,

    /// <summary>An engineering task was continued from its checkpoint.</summary>
    TaskResumed,

    /// <summary>The tests ran before the first change of an engineering task.</summary>
    BaselineCompleted,

    /// <summary>A tool call was not allowed by the permissions, or the user did not approve it.</summary>
    PermissionDenied,

    /// <summary>A model call failed for a passing reason and is tried again.</summary>
    ModelRetried,

    /// <summary>The run used up a resource limit and was stopped.</summary>
    LimitReached,

    /// <summary>What the run used was reported: its model calls, tokens, cost, tool calls and durations.</summary>
    UsageReported,

    /// <summary>The service refused the tools of the first request in the native form, so the run went on with the text protocol.</summary>
    NativeToolsRefused,

    /// <summary>Files of the workspace changed between two messages of a conversation, and not through the agent.</summary>
    WorkspaceChanged,

    /// <summary>A conversation went on with a digest of its earlier messages, because they could not be sent as they were.</summary>
    ConversationDigested,

    /// <summary>The language model wrote text that is not the answer of the run: beside its tool calls, or as an answer that was not accepted.</summary>
    ModelCommented,
}
