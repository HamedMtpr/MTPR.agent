using System.Text;

namespace MTPR.Agent.Core.Models;

/// <summary>
/// A part of a call of a tool that a stream carries. A provider sends the identifier and the name of a call first and its arguments
/// in pieces, or the whole call at once; the position of the call in the answer tells the parts of one call from those of another.
/// </summary>
/// <param name="Index">The position of the call in the answer, starting with 0.</param>
/// <param name="Id">The identifier of the call, when this part carries it.</param>
/// <param name="Name">The name of the tool, when this part carries it.</param>
/// <param name="Arguments">The piece of the arguments that this part adds; empty when it adds none.</param>
public sealed record ToolCallDelta(int Index, string? Id, string? Name, string Arguments)
{
    /// <summary>
    /// Gets what the provider asks to receive back with the call, when this part carries it.
    /// </summary>
    public string? Signature { get; init; }

    /// <summary>
    /// Puts the parts of the calls of a stream together.
    /// </summary>
    /// <param name="deltas">The parts in the order in which they arrived.</param>
    /// <returns>The calls in the order of their positions. A call whose arguments never came has the arguments <c>{}</c>.</returns>
    public static IReadOnlyList<NativeToolCall> Assemble(IEnumerable<ToolCallDelta> deltas)
    {
        ArgumentNullException.ThrowIfNull(deltas);

        SortedDictionary<int, Parts> calls = new();

        foreach (var delta in deltas)
        {
            if (!calls.TryGetValue(delta.Index, out var parts))
            {
                parts = new();
                calls[delta.Index] = parts;
            }

            parts.Id ??= delta.Id;
            parts.Name ??= delta.Name;
            parts.Signature ??= delta.Signature;
            parts.Arguments.Append(delta.Arguments);
        }

        return [.. calls.Values.Select(parts => parts.ToCall())];
    }

    private sealed class Parts
    {
        public string? Id { get; set; }

        public string? Name { get; set; }

        public string? Signature { get; set; }

        public StringBuilder Arguments { get; } = new();

        public NativeToolCall ToCall() =>
            new(Id ?? string.Empty, Name ?? string.Empty, Arguments.Length == 0 ? "{}" : Arguments.ToString()) { Signature = Signature };
    }
}
