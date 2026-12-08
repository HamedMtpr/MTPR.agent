using MTPR.Agent.Core.Abstractions.Agents;

namespace MTPR.Agent.Core.Builders;

/// <summary>
/// Joins the context of several builders, in their order, into the context of one run.
/// </summary>
/// <param name="builders">The builders whose context is joined.</param>
public sealed class CompositeContextBuilder(IReadOnlyList<IContextBuilder> builders) : IContextBuilder
{
    /// <inheritdoc />
    public async Task<string> BuildAsync(IAgentTask task, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(task);

        List<string> blocks = [];

        foreach (var builder in builders)
        {
            var block = await builder.BuildAsync(task, cancellationToken);

            if (block.Length > 0)
            {
                blocks.Add(block);
            }
        }

        return string.Join($"{Environment.NewLine}{Environment.NewLine}", blocks);
    }
}
