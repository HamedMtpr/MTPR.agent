using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Models;

namespace MTPR.Agent.Core.Registries;

/// <summary>
/// Immutable registry of tools, indexed by their unique names.
/// </summary>
/// <param name="tools">Tools to register.</param>
/// <exception cref="ArgumentException">
/// Two tools share the same name, or a composite tool has a step that is not registered or that is itself composite.
/// </exception>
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

        // A composite call runs registered tools, one level deep: its steps are the calls that the limits and the audit log count.
        foreach (var composite in toolsByName.Values.OfType<ICompositeTool>())
        {
            var invalid = composite.StepNames.FirstOrDefault(step => toolsByName.GetValueOrDefault(step) is null or ICompositeTool);

            if (invalid is not null)
            {
                throw new ArgumentException(
                    $"The composite tool '{composite.Definition.Name}' runs '{invalid}', which is not a registered tool that runs by itself.",
                    nameof(tools));
            }
        }

        return toolsByName;
    }
}
