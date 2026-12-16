namespace MTPR.Agent.Evaluation.Running;

/// <summary>
/// The directories and the files of one run. Only the workspace is given to the agent; everything else lies next to it,
/// where neither the tools of the agent nor the repository can change it.
/// </summary>
/// <param name="Root">The full path of the directory of the run.</param>
internal sealed record RunLayout(string Root)
{
    /// <summary>
    /// Makes sure that the directory of the run holds nothing yet. A run never adds to what another run left, so that it starts from the scenario alone.
    /// </summary>
    /// <exception cref="EvaluationException">The directory holds something.</exception>
    public void EnsureUnused()
    {
        if (Directory.Exists(Root) && Directory.EnumerateFileSystemEntries(Root).Any())
        {
            throw new EvaluationException(
                $"The directory '{Root}' is not empty. Every run needs a directory of its own: name another directory for the runs, or remove the run that it holds.");
        }
    }

    /// <summary>
    /// Gets the repository that the agent works in.
    /// </summary>
    public string Workspace => Path.Combine(Root, "workspace");

    /// <summary>
    /// Gets the documentation that the agent reaches only through its knowledge tools.
    /// </summary>
    public string Knowledge => Path.Combine(Root, "knowledge");

    /// <summary>
    /// Gets the directory of the configuration files of the host.
    /// </summary>
    public string Settings => Path.Combine(Root, "settings");

    /// <summary>
    /// Gets the directory of the audit logs.
    /// </summary>
    public string Audit => Path.Combine(Root, "audit");

    /// <summary>
    /// Gets the data directory of the agent service that a run through the service starts.
    /// </summary>
    public string Service => Path.Combine(Root, "service");

    /// <summary>
    /// Gets the directory of the checkpoints of the task.
    /// </summary>
    public string Checkpoints => Path.Combine(Root, "state", "tasks");

    /// <summary>
    /// Gets the file of the memory of the agent.
    /// </summary>
    public string MemoryFile => Path.Combine(Root, "state", "memory.json");

    /// <summary>
    /// Gets the directory in which the checks build and test copies of the workspace.
    /// </summary>
    public string Checks => Path.Combine(Root, "checks");

    /// <summary>
    /// Gets the file of the result of the run.
    /// </summary>
    public string ResultFile => Path.Combine(Root, "result.json");

    /// <summary>
    /// Gets the file of the recording of the model calls of the run.
    /// </summary>
    public string RecordingFile => Path.Combine(Root, "recording.json");

    /// <summary>
    /// Gets the file of the execution log of the run, one event per line.
    /// </summary>
    public string EventsFile => Path.Combine(Root, "events.jsonl");
}
