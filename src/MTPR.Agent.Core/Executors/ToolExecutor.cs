using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Exceptions;
using MTPR.Agent.Core.Models;

namespace MTPR.Agent.Core.Executors;

/// <summary>
/// Resolves tools from the registry, validates their arguments, and invokes them.
/// </summary>
public sealed class ToolExecutor(IToolRegistry registry, IJsonSchemaValidator validator) : IToolExecutor
{
    /// <inheritdoc />
    public async Task<ToolResult> ExecuteAsync(ToolCall call, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(call);

        var tool = registry.Find(call.Name);

        if (tool is null)
        {
            // A model that guesses a name, or that brings the name of a tool of another program, reads the names that exist.
            var names = registry.Definitions.Select(definition => definition.Name).ToList();

            return failed(
                call,
                names.Count == 0 ? $"Unknown tool '{call.Name}'. No tool is registered." : $"Unknown tool '{call.Name}'. The tools are: {string.Join(", ", names)}.");
        }

        SchemaValidationResult validation;

        try
        {
            validation = validator.Validate(tool.Definition.ParametersSchema, call.Arguments);
        }
        catch (Exception exception)
        {
            return failed(call, $"Tool '{call.Name}' has a parameters schema that is not supported: {exception.Message}");
        }

        if (!validation.IsValid)
        {
            return failed(call, $"Invalid arguments: {string.Join(" ", validation.Errors)}");
        }

        try
        {
            return await tool.ExecuteAsync(call, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (ResourceLimitException)
        {
            // A limit of the run is used up, which ends the run and is not the failure of a tool.
            throw;
        }
        catch (PolicyViolationException exception)
        {
            return new(call.Id, ToolStatus.Denied, exception.Message);
        }
        catch (Exception exception)
        {
            return failed(call, $"Tool '{call.Name}' failed: {exception.Message}");
        }
    }

    private static ToolResult failed(ToolCall call, string content) =>
        new(call.Id, ToolStatus.Failed, content);
}
