namespace MTPR.Agent.Core.Options;

/// <summary>
/// How the agent calls its tools: in its own text protocol, or in the native form of its provider.
/// </summary>
public enum ToolCallForm
{
    /// <summary>
    /// The text protocol of the agent: the instructions describe the tools, and the model writes a call as a fenced block named
    /// <c>tool_call</c> in the text of its reply. Every service, server and responder reads it.
    /// </summary>
    Text,

    /// <summary>
    /// The native form of the provider: the tools go with every request in the form of the provider, the model answers with structured
    /// calls, and every result goes back bound to its call.
    /// </summary>
    Native,

    /// <summary>
    /// The native form, and the text protocol for the rest of a run whose service refuses the tools of its first request.
    /// </summary>
    Auto,
}
