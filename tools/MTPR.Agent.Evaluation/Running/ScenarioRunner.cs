using System.Globalization;
using System.Text.Json.Nodes;
using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Exceptions;
using MTPR.Agent.Core.Factories;
using MTPR.Agent.Core.Models.Agents;
using MTPR.Agent.Core.Models.Engineering;
using MTPR.Agent.Evaluation.Checks;
using MTPR.Agent.Evaluation.Results;

namespace MTPR.Agent.Evaluation.Running;

/// <summary>
/// Runs one scenario: it prepares the workspace, starts a host of the agent with the settings of the scenario, lets the agent work on the task,
/// continues the task when a limit stopped it and the scenario says so, and checks what the run left behind.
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
        var settings = writeSettings(request);
        ScriptedApprovalService approval = new(scenario.Approve);
        List<AgentResult> runs = [];
        AuditFacts audit;
        RunUsage usage;

        output.WriteLine($"[{request.Display}] The agent starts in '{layout.Workspace}'.");

        using (EventRecorder events = new(layout.EventsFile, output, request.Display))
        {
            var (outcome, auditKey) = await workAsync(request, settings, model, approval, events, resume: false, cancellationToken);

            runs.Add(outcome);

            if (outcome.Status == AgentStatus.ResourceLimitReached && scenario.Continuation is { } continuation)
            {
                // The host raises what stopped the task and continues it with a new runner, as it does for a user who decides to go on.
                output.WriteLine($"[{request.Display}] A limit stopped the task. It is continued with the settings of the continuation.");
                settings.Add(write(layout, "continuation.json", continuation.GetRawText()));
                (outcome, auditKey) = await workAsync(request, settings, model, approval, events, resume: true, cancellationToken);
                runs.Add(outcome);
            }

            cancellationToken.ThrowIfCancellationRequested();
            audit = await AuditFacts.ReadAsync(layout.Audit, auditKey, cancellationToken);
            usage = RunUsage.Of(runs, audit, events, approval.Requests, request.Model.Simulated);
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

    private async Task<(AgentResult Outcome, byte[]? AuditKey)> workAsync(
        RunRequest request,
        List<string> settings,
        ILanguageModel model,
        ScriptedApprovalService approval,
        EventRecorder events,
        bool resume,
        CancellationToken cancellationToken)
    {
        using var host = start(request, settings);
        var work = assemble(host, request, model, approval, events, resume);

        return (await work(cancellationToken), host.Configuration.GetAuditKey());
    }

    private AgentHost start(RunRequest request, List<string> settings)
    {
        try
        {
            return AgentHost.Start(settings, environment, request.Layout.Workspace);
        }
        catch (ConfigurationException exception)
        {
            throw new EvaluationException($"The settings of the scenario '{request.Scenario.Name}' cannot be used. {exception.Message}", exception);
        }
    }

    /// <returns>The work of the run: a coding task, an engineering task, or the continuation of an engineering task.</returns>
    private static Func<CancellationToken, Task<AgentResult>> assemble(
        AgentHost host,
        RunRequest request,
        ILanguageModel model,
        ScriptedApprovalService approval,
        EventRecorder events,
        bool resume)
    {
        var (scenario, layout) = (request.Scenario, request.Layout);

        try
        {
            // Documentation of the scenario that lies outside the workspace is reached through the knowledge tools only.
            var knowledge = scenario.Knowledge
                ? WorkspaceKnowledgeFactory.Create(
                    layout.Workspace,
                    new(Directory.Exists(layout.Knowledge) ? [layout.Knowledge] : [], layout.MemoryFile),
                    events)
                : null;

            if (scenario.Kind is not { } kind)
            {
                var coding = host.CreateCodingRunner(model, approval, events, knowledge);

                return token => coding.RunAsync(new AgentTask(scenario.Task), token);
            }

            var engineering = host.CreateEngineeringRunner(model, approval, events, knowledge, layout.Checkpoints);

            return resume
                ? token => engineering.ResumeAsync(taskIdentifier, token)
                : token => engineering.RunAsync(new EngineeringTask(scenario.Task, kind, scenario.Target, taskIdentifier), token);
        }
        catch (ArgumentException exception)
        {
            throw new EvaluationException($"The agent cannot be assembled for the scenario '{scenario.Name}'. {exception.Message}", exception);
        }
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
