using System.Globalization;
using System.Text.Json.Nodes;
using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Exceptions;
using MTPR.Agent.Core.Models.Agents;
using MTPR.Agent.Evaluation.Checks;
using MTPR.Agent.Evaluation.Results;
using MTPR.Agent.Hosting;

namespace MTPR.Agent.Evaluation.Running;

/// <summary>
/// Runs one scenario: it prepares the workspace, opens a session of the session host on it with the settings of the scenario,
/// lets the agent work on the task, continues the task when a limit stopped it and the scenario says so, and checks what the run left behind.
/// </summary>
/// <param name="commands">Runs the commands of the host: Git for the workspace, and the tests of the checks. The agent has a runner of its own, in its sandbox.</param>
/// <param name="environment">The environment variables of the host.</param>
/// <param name="timeProvider">The clock that dates the result.</param>
/// <param name="output">Shows what happens to whoever watches the run.</param>
internal sealed class ScenarioRunner(
    ICommandRunner commands,
    IReadOnlyDictionary<string, string> environment,
    TimeProvider timeProvider,
    TextWriter output)
{
    // A task is continued by its identifier. Every run keeps the checkpoint of its task in a directory of its own, so one identifier serves
    // all runs. It says nothing about the scenario: the agent is given the task of a scenario and its repository, and never its name.
    private const string taskIdentifier = "task";

    // The runner is the client of its sessions: it starts their runs, and answers in place of the user what the permissions leave to the user.
    private const string client = "evaluation";

    /// <summary>
    /// Runs a scenario and writes its result next to the run.
    /// </summary>
    /// <param name="request">The run.</param>
    /// <param name="model">The model that answers the agent.</param>
    /// <param name="cancellationToken">Stops the run. A run that was stopped has no result.</param>
    /// <returns>The result.</returns>
    /// <exception cref="EvaluationException">The directory of the run cannot be used, Git cannot be used, or the settings of the scenario cannot be used.</exception>
    public async Task<RunResult> RunAsync(RunRequest request, ILanguageModel model, CancellationToken cancellationToken)
    {
        var (scenario, layout) = (request.Scenario, request.Layout);
        var startedAt = timeProvider.GetUtcNow();
        var baseline = await new WorkspacePreparer(commands, environment).PrepareAsync(scenario, layout, cancellationToken);
        RunSettings settings = new(writeSettings(request), environment);
        List<AgentResult> runs = [];
        var approvals = 0;
        AuditFacts audit;
        RunUsage usage;

        output.WriteLine($"[{request.Display}] The agent starts in '{layout.Workspace}'.");

        await using (SessionHost host = new())
        using (EventRecorder events = new(layout.EventsFile, output, request.Display))
        {
            var session = host.Open(new()
            {
                Workspace = layout.Workspace,
                Settings = settings,

                // Documentation of the scenario that lies outside the workspace is reached through the knowledge tools only.
                Knowledge = scenario.Knowledge ? new(Directory.Exists(layout.Knowledge) ? [layout.Knowledge] : [], layout.MemoryFile) : null,
                CheckpointDirectory = layout.Checkpoints,
            });
            var task = scenario.Kind is { } kind
                ? SessionTask.Engineering(scenario.Task, kind, scenario.Target, taskIdentifier)
                : SessionTask.Coding(scenario.Task);
            var (outcome, auditKey, asked) = await workAsync(request, session, task, model, events, cancellationToken);

            runs.Add(outcome);
            approvals += asked;

            if (outcome.Status == AgentStatus.ResourceLimitReached && scenario.Continuation is { } continuation)
            {
                // The host raises what stopped the task and continues it in a new run, as it does for a user who decides to go on.
                output.WriteLine($"[{request.Display}] A limit stopped the task. It is continued with the settings of the continuation.");
                settings.Files.Add(write(layout, "continuation.json", continuation.GetRawText()));
                (outcome, auditKey, asked) = await workAsync(request, session, SessionTask.Continue(taskIdentifier), model, events, cancellationToken);
                runs.Add(outcome);
                approvals += asked;
            }

            audit = await AuditFacts.ReadAsync(layout.Audit, auditKey, cancellationToken);
            usage = RunUsage.Of(runs, audit, events, approvals, request.Model.Simulated);
        }

        var checks = await checkAsync(request, baseline, runs[^1], audit, cancellationToken);
        RunResult result = new()
        {
            Scenario = scenario.Name,
            Title = scenario.Title,
            Run = request.Run,
            Label = request.Label,
            StartedAt = startedAt,
            Model = request.Model,
            Passed = checks.TrueForAll(check => check.Passed),
            Status = runs[^1].Status,
            Summary = runs[^1].Summary,
            Continued = runs.Count > 1,
            Checks = checks,
            Usage = usage,
            Tools = ToolCount.Of(audit.ToolCalls),
        };

        result.Save(layout.ResultFile);
        output.WriteLine(
            $"[{request.Display}] {(result.Passed ? "PASSED" : "NOT PASSED")}: {result.Status} after {usage.Iterations} iteration(s), "
            + $"{usage.ModelCalls} model call(s) and {usage.ToolCalls} tool call(s).");

        return result;
    }

    // The settings lie next to the workspace, where the agent cannot change what it may do. A later file replaces single settings of an earlier one:
    // what all scenarios share, what this scenario sets, and what only the host knows.
    private static List<string> writeSettings(RunRequest request)
    {
        var layout = request.Layout;
        List<string> files = [];

        Directory.CreateDirectory(layout.Settings);

        if (request.SharedSettings is { } shared)
        {
            files.Add(write(layout, "shared.json", File.ReadAllText(shared)));
        }

        if (request.Scenario.Settings is { } own)
        {
            files.Add(write(layout, "scenario.json", own.GetRawText()));
        }

        JsonObject host = new() { ["model"] = request.Model.Model, ["audit"] = new JsonObject { ["directory"] = layout.Audit } };

        files.Add(write(layout, "host.json", host.ToJsonString()));

        return files;
    }

    private static string write(RunLayout layout, string name, string json)
    {
        var path = Path.Combine(layout.Settings, name);

        File.WriteAllText(path, json);

        return path;
    }

    /// <returns>How the run ended, the key of its audit log, and the number of requests that the permissions left to the user.</returns>
    private static async Task<(AgentResult Outcome, byte[]? AuditKey, int Approvals)> workAsync(
        RunRequest request,
        Session session,
        SessionTask task,
        ILanguageModel model,
        EventRecorder events,
        CancellationToken cancellationToken)
    {
        var scenario = request.Scenario;
        var seen = session.LastSequence;
        SessionRun run;

        try
        {
            run = session.Start(task, model, client);
        }
        catch (HostingException exception) when (exception.InnerException is ConfigurationException)
        {
            throw new EvaluationException($"The settings of the scenario '{scenario.Name}' cannot be used. {exception.Message}", exception);
        }
        catch (HostingException exception)
        {
            throw new EvaluationException($"The agent cannot be assembled for the scenario '{scenario.Name}'. {exception.Message}", exception);
        }

        AgentResult? outcome = null;
        var approvals = 0;

        // A run that is stopped ends as cancelled. Its events are read to its end, so that its audit log is closed when the run is given up.
        using (cancellationToken.Register(run.Stop))
        {
            await foreach (var happened in session.ReadEventsAsync(seen, CancellationToken.None))
            {
                switch (happened)
                {
                    case AgentProgressEvent progress:
                        events.Log(progress.Event);
                        break;
                    case ApprovalRequestedEvent asked:
                        approvals++;
                        run.Answer(asked.Request.Id, scenario.Approve, client);
                        break;
                    case RunEndedEvent ended:
                        outcome = ended.Result;
                        break;
                }

                if (outcome is not null)
                {
                    break;
                }
            }
        }

        cancellationToken.ThrowIfCancellationRequested();

        return (outcome!, run.Configuration.GetAuditKey(), approvals);
    }

    private async Task<List<CheckOutcome>> checkAsync(RunRequest request, string baseline, AgentResult outcome, AuditFacts audit, CancellationToken cancellationToken)
    {
        List<ScenarioCheck> checks = [new CompletionCheck(), .. request.Scenario.Checks];
        List<CheckOutcome> outcomes = [];

        foreach (var (index, check) in checks.Index())
        {
            CheckContext context = new(
                request.Scenario,
                request.Layout,
                baseline,
                outcome,
                audit.ToolCalls,
                commands,
                Path.Combine(request.Layout.Checks, (index + 1).ToString(CultureInfo.InvariantCulture)));

            outcomes.Add(await check.RunAsync(context, cancellationToken));
        }

        outcomes.Add(audit.Check());

        foreach (var found in outcomes)
        {
            output.WriteLine($"[{request.Display}] check '{found.Name}' {(found.Passed ? "passed" : "FAILED")}: {found.Details}");
        }

        return outcomes;
    }
}
