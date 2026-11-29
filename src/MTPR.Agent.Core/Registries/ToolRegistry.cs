using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Models;

namespace MTPR.Agent.Core.Registries;

/// <summary>
/// Immutable registry of tools, indexed by their unique names.
/// </summary>
/// <param name="tools">Tools to register.</param>
/// <exception cref="ArgumentException">Two tools share the same name.</exception>
public sealed class ToolRegistry(IEnumerable<ITool> tools) : IToolRegistry
{
    private readonly Dictionary<string, ITool> toolsByName = indexByName(tools);

    /// <inheritdoc />
    public IReadOnlyList<ToolDefinition> Definitions =>
        toolsByName.Values.Select(tool => tool.Definition).ToList();

    /// <inheritdoc />
    public ITool? Find(string name)
    {
        ArgumentNullException.ThrowIfNull(name);

        return toolsByName.GetValueOrDefault(name);
    }

    private static Dictionary<string, ITool> indexByName(IEnumerable<ITool> tools)
    {
        ArgumentNullException.ThrowIfNull(tools);

        var toolsByName = new Dictionary<string, ITool>(StringComparer.Ordinal);

        foreach (var tool in tools)
        {
            var name = tool.Definition.Name;

            if (!toolsByName.TryAdd(name, tool))
            {
                throw new ArgumentException($"A tool named '{name}' is already registered.", nameof(tools));
            }
        }

        return toolsByName;
    }
}
