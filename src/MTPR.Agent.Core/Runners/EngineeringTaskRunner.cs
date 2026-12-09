using System.Text.Json;
using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Abstractions.Agents;
using MTPR.Agent.Core.Builders;
using MTPR.Agent.Core.Engineering;
using MTPR.Agent.Core.Exceptions;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Models.Agents;
using MTPR.Agent.Core.Models.Coding;
using MTPR.Agent.Core.Models.Engineering;
using MTPR.Agent.Core.Options;

namespace MTPR.Agent.Core.Runners;

/// <summary>
/// Runs an engineering task with the workflow and the evidence of its kind, keeps its state in a checkpoint,
/// and continues a task from its checkpoint after an interruption or a limit.
/// A runner works on one task: create a new runner for another task and for continuing a task.
/// </summary>
/// <param name="runner">Runs the agent loop of the task.</param>
/// <param name="executor">Runs the tests before the first change through the tools of the task.</param>
/// <param name="checkpointer">Starts, restores and saves the task.</param>
/// <param name="session">The state of the task that the tools, the criteria and the checkpointer share.</param>
/// <param name="logger">Receives the events of the task.</param>
/// <param name="options">Settings of the task.</param>
public sealed class EngineeringTaskRunner(
    IAgentRunner runner,
    IToolExecutor executor,
    TaskCheckpointer checkpointer,
    CodingSession session,
    IAgentLogger logger,
    EngineeringOptions options)
{
    private const string testTool = "run_tests";
    private const int maxBaselineOutputCharacters = 2_000;

    private bool started;

    /// <summary>
    /// Starts a task and works on it until it completes, fails, is cancelled or reaches a limit.
    /// </summary>
    /// <param name="task">The task to work on.</param>
    /// <param name="cancellationToken">Token used to cancel the run. The state of a cancelled task is saved.</param>
    /// <returns>The outcome of the run. A task that did not complete can be continued with <see cref="ResumeAsync"/> by a new runner.</returns>
    /// <exception cref="InvalidOperationException">The runner already worked on a task, or a task with the identifier already has a checkpoint.</exception>
    public async Task<AgentResult> RunAsync(EngineeringTask task, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(task);
        ensureNotStarted();

        await checkpointer.BeginAsync(task, cancellationToken);

        return await workAsync(task, AgentEventKind.TaskStarted, cancellationToken);
    }

    /// <summary>
    /// Continues a task from its checkpoint: the plan, the progress notes and the evidence of the earlier runs are restored,
    /// and a new run works on what remains. The conversation of the earlier runs is not kept.
    /// </summary>
    /// <param name="taskId">The identifier of the task.</param>
    /// <param name="cancellationToken">Token used to cancel the run. The state of a cancelled task is saved.</param>
    /// <returns>The outcome of the run.</returns>
    /// <exception cref="InvalidOperationException">The runner already worked on a task, the task has no checkpoint, or it is complete.</exception>
    /// <exception cref="InvalidDataException">The checkpoint of the task cannot be understood.</exception>
    public async Task<AgentResult> ResumeAsync(string taskId, CancellationToken cancellationToken)
    {
        ensureNotStarted();

        var task = await checkpointer.ResumeAsync(taskId, cancellationToken);

        return await workAsync(task, AgentEventKind.TaskResumed, cancellationToken);
    }

    private void ensureNotStarted()
    {
        if (started)
        {
            throw new InvalidOperationException(
                "The runner already worked on a task. Create a new runner for another task and for continuing a task.");
        }
    }

    private async Task<AgentResult> workAsync(EngineeringTask task, AgentEventKind startKind, CancellationToken cancellationToken)
    {
        started = true;
        logger.Log(new(startKind, 0, $"{task.Id}: {EngineeringWorkflow.NameOf(task.Kind)} task"));

        var stopped = await establishBaselineAsync(task, cancellationToken);

        if (stopped is null)
        {
            return await runner.RunAsync(task, cancellationToken);
        }

        // The loop did not run, so the outcome is saved here.
        await RunCheckpoint.SaveAsync(checkpointer, logger, task, stopped, 0);

        return stopped;
    }

    /// <returns>The outcome that ends the task before its loop, or <see langword="null"/> when the loop can start.</returns>
    private async Task<AgentResult?> establishBaselineAsync(EngineeringTask task, CancellationToken cancellationToken)
    {
        // A task that is continued keeps the baseline of its first run, and after a change a baseline cannot be established any more.
        if (!options.RunBaselineTests
            || !EngineeringEvidence.NeedsBaseline(task.Kind)
            || EngineeringEvidence.BaselineOf(session) is not null
            || session.ChangedPaths.Count > 0)
        {
            return null;
        }

        ToolResult result;

        try
        {
            result = await executor.ExecuteAsync(new("baseline", testTool, baselineArguments(task)), cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return new(AgentStatus.Cancelled, "The run was cancelled.");
        }
        catch (ResourceLimitException exception)
        {
            return new(AgentStatus.ResourceLimitReached, exception.Message);
        }

        if (result.Status == ToolStatus.Succeeded)
        {
            logger.Log(new(AgentEventKind.BaselineCompleted, 0, $"{session.TestCount} test(s) passed before the first change."));

            return null;
        }

        logger.Log(new(AgentEventKind.BaselineCompleted, 0, "The tests did not pass before the first change."));

        return new(
            AgentStatus.Failed,
            $"A {EngineeringWorkflow.NameOf(task.Kind)} task starts from tests that pass, so that it can show what it kept working."
            + " The tests did not pass before the first change, so the task was not started."
            + " Make the tests pass or give the task a target whose tests pass, and continue the task."
            + $"{Environment.NewLine}{Environment.NewLine}{ContextText.Shorten(result.Content, maxBaselineOutputCharacters)}");
    }

    private static JsonElement baselineArguments(EngineeringTask task) =>
        JsonSerializer.SerializeToElement(
            task.Target.Length == 0
                ? new Dictionary<string, string>()
                : new Dictionary<string, string> { ["target"] = task.Target });
}
