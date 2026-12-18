using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Configuration;
using MTPR.Agent.Core.Models.Agents;
using MTPR.Agent.Evaluation.Checks;
using MTPR.Agent.Evaluation.Results;
using MTPR.Agent.Hosting;

namespace MTPR.Agent.Evaluation.Running;

/// <summary>
/// Runs one scenario: it prepares the workspace, opens a session on it with the settings of the scenario, lets the agent work on the task,
/// continues the task when a limit stopped it and the scenario says so, and checks what the run left behind. The session is one of the session host
/// in this process, or one of an agent service that the runner starts for the run and drives through the protocol.
/// </summary>
/// <param name="commands">Runs the commands of the host: Git for the workspace, and the tests of the checks. The agent has a runner of its own, in its sandbox.</param>
/// <param name="environment">The environment variables of the host.</param>
/// <param name="timeProvider">The clock that dates the result.</param>
/// <param name="output">Shows what happens to whoever watches the run.</param>
/// <param name="throughService">Whether the runs work in a session of the agent service.</param>
internal sealed class ScenarioRunner(
    ICommandRunner commands,
    IReadOnlyDictionary<string, string> environment,
    TimeProvider timeProvider,
    TextWriter output,
    bool throughService = false)
{
    /// <summary>
    /// The name of the runner as the client of its sessions: it starts their runs, and answers in place of the user what the permissions leave to the user.
    /// </summary>
    public const string Client = "evaluation";

    // A task is continued by its identifier. Every run keeps the checkpoint of its task in a directory of its own, so one identifier serves
    // all runs. It says nothing about the scenario: the agent is given the task of a scenario and its repository, and never its name.
    private const string taskIdentifier = "task";

    // The settings of the continuation are written into this file before the task is continued. Until then it does not exist, and no run reads it.
    private const string continuationFile = "continuation.json";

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
        SessionSettings settings = new(writeSettings(request), environment);
        List<AgentResult> runs = [];
        var approvals = 0;
        AgentConfiguration configuration;
        AuditFacts audit;
        RunUsage usage;

        output.WriteLine($"[{request.Display}] The agent starts in '{layout.Workspace}'{(throughService ? " through the agent service" : string.Empty)}.");

        using (EventRecorder events = new(layout.EventsFile, output, request.Display))
        {
            SessionOptions options = new()
            {
                Workspace = layout.Workspace,
                Settings = settings,

                // Documentation of the scenario that lies outside the workspace is reached through the knowledge tools only.
                Knowledge = scenario.Knowledge ? new(Directory.Exists(layout.Knowledge) ? [layout.Knowledge] : [], layout.MemoryFile) : null,
                CheckpointDirectory = layout.Checkpoints,
            };

            await using (IScenarioSession session = throughService
                ? await ServiceSession.OpenAsync(scenario, layout, options, events, cancellationToken)
                : new HostSession(scenario, options, events))
            {
                var task = scenario.Kind is { } kind
                    ? SessionTask.Engineering(scenario.Task, kind, scenario.Target, taskIdentifier)
                    : SessionTask.Coding(scenario.Task);
                var (outcome, asked) = await session.RunAsync(task, model, cancellationToken);

                runs.Add(outcome);
                approvals += asked;

                if (outcome.Status == AgentStatus.ResourceLimitReached && scenario.Continuation is { } continuation)
                {
                    // The host raises what stopped the task and continues it in a new run, as it does for a user who decides to go on.
                    output.WriteLine($"[{request.Display}] A limit stopped the task. It is continued with the settings of the continuation.");
                    write(layout, continuationFile, continuation.GetRawText());
                    (outcome, asked) = await session.RunAsync(SessionTask.Continue(taskIdentifier), model, cancellationToken);
                    runs.Add(outcome);
                    approvals += asked;
                }
            }

            // The runs read their settings when they started, so the key of their audit logs is the key of the settings after the last run.
            configuration = AgentConfigurationLoader.Load(settings.Files, environment);
            audit = await AuditFacts.ReadAsync(layout.Audit, configuration.GetAuditKey(), cancellationToken);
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
            ToolCalls = JsonNamingPolicy.CamelCase.ConvertName(configuration.Agent.ToolCalls.ToString()),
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
    // what all scenarios share, what this scenario sets, what the command adds to every run, what only the host knows, and what a continuation
    // of the task changes.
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

        if (request.CommandSettings is { } command)
        {
            files.Add(write(layout, "command.json", File.ReadAllText(command)));
        }

        JsonObject host = new() { ["model"] = request.Model.Model, ["audit"] = new JsonObject { ["directory"] = layout.Audit } };

        // A recording answers in the form in which it was made, whatever form the other settings choose.
        if (request.ToolCalls is { } form)
        {
            host["toolCalls"] = form;
        }

        files.Add(write(layout, "host.json", host.ToJsonString()));
        files.Add(Path.Combine(layout.Settings, continuationFile));

        return files;
    }

    private static string write(RunLayout layout, string name, string json)
    {
        var path = Path.Combine(layout.Settings, name);

        File.WriteAllText(path, json);

        return path;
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
