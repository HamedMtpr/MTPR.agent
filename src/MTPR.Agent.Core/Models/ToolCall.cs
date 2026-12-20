using System.Text.Json;
using MTPR.Agent.Core.Abstractions;

namespace MTPR.Agent.Core.Models;

/// <summary>
/// A request from the language model to invoke a tool.
/// </summary>
/// <param name="Id">Identifier assigned by the language model, used to match the result.</param>
/// <param name="Name">Name of the requested tool.</param>
/// <param name="Arguments">JSON arguments supplied by the language model.</param>
public sealed record ToolCall(
    string Id,
    string Name,
    JsonElement Arguments)
{
    /// <summary>
    /// Gets the identifier of the composite call that runs this call as one of its steps; <see langword="null"/> for a call of the model.
    /// </summary>
    public string? ParentId { get; init; }

    /// <summary>
    /// Gets what runs the steps of a call of a composite tool as the runner runs every call; <see langword="null"/> for any other call,
    /// and for a call that no runner dispatched.
    /// </summary>
    public IToolCallDispatcher? Steps { get; init; }
}
