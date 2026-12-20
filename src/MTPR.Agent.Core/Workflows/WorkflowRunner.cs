using MTPR.Agent.Core.Abstractions.Agents;
using MTPR.Agent.Core.Exceptions;
using MTPR.Agent.Core.Models.Agents;

namespace MTPR.Agent.Core.Workflows;

/// <summary>
/// Runs a workflow of the agent, which a host chooses by its name. A workflow calls no model: it runs the tools of the agent as they are,
/// through the executor of every tool call. Like a run of the agent, a workflow always ends with an outcome, and with production options
/// the outcome carries the report of what it used.
/// </summary>
public sealed class WorkflowRunner
{
    private readonly VerifyModuleWorkflow verifyModule;
    private readonly IAgentLogger logger;
    private readonly IRunMonitor? monitor;

    internal WorkflowRunner(VerifyModuleWorkflow verifyModule, IAgentLogger logger, IRunMonitor? monitor)
    {
        this.verifyModule = verifyModule;
        this.logger = logger;
        this.monitor = monitor;
    }

    /// <summary>
    /// Runs a workflow.
    /// </summary>
    /// <param name="workflow">The name of the workflow, one of <see cref="WorkflowNames.All"/>.</param>
    /// <param name="input">The input of the workflow, such as the name of a module.</param>
    /// <param name="cancellationToken">Stops the workflow; it then ends as cancelled.</param>
    /// <returns>The outcome.</returns>
    /// <exception cref="ArgumentException">No workflow has the name, or the input is empty.</exception>
    public async Task<AgentResult> RunAsync(string workflow, string input, CancellationToken cancellationToken)
    {
        if (!WorkflowNames.All.Contains(workflow, StringComparer.Ordinal))
        {
            throw new ArgumentException($"No workflow is named '{workflow}'. The workflows are: {string.Join(", ", WorkflowNames.All)}.", nameof(workflow));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(input);

        logger.Log(new(AgentEventKind.RunStarted, 0, $"{workflow}: {input}"));

        AgentResult result;

        try
        {
            result = await verifyModule.RunAsync(input, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            result = new(AgentStatus.Cancelled, "The workflow was cancelled.");
        }
        catch (ResourceLimitException exception)
        {
            logger.Log(new(AgentEventKind.LimitReached, 0, exception.Message));
            result = new(AgentStatus.ResourceLimitReached, exception.Message);
        }
        catch (Exception exception)
        {
            // Whatever went wrong, the workflow ends with an outcome, as a run of the agent does.
            result = new(AgentStatus.Failed, $"The workflow stopped because of an unexpected error: {exception.Message}");
        }

        if (monitor is not null)
        {
            var usage = monitor.Complete(result);

            logger.Log(new(AgentEventKind.UsageReported, 0, usage.Describe()));
            result = result with { Report = usage };
        }

        logger.Log(new(AgentEventKind.RunCompleted, 0, $"{result.Status}: {result.Summary}"));

        return result;
    }
}
