namespace MTPR.Agent.Core.Models;

/// <summary>
/// A call of a tool as a model writes it in the native form of its provider. The provider gives the call an identifier, and the result
/// goes back bound to it. The arguments stay as the model wrote them, so that a call whose arguments are no JSON object can be answered
/// as a call that cannot be read, and so that the call goes back to the provider unchanged.
/// </summary>
/// <param name="Id">The identifier that the provider gave the call; empty when the provider gives none.</param>
/// <param name="Name">The name of the tool.</param>
/// <param name="Arguments">The arguments as JSON text.</param>
public sealed record NativeToolCall(string Id, string Name, string Arguments)
{
    /// <summary>
    /// Gets what the provider asks to receive back with the call, such as the thought signature of Gemini; <see langword="null"/> for none.
    /// </summary>
    public string? Signature { get; init; }
}
