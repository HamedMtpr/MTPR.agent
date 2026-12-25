namespace MTPR.Agent.Hosting;

/// <summary>
/// A run started.
/// </summary>
/// <param name="Sequence">The number of the event in its session.</param>
/// <param name="Time">When the run started.</param>
/// <param name="Run">The run.</param>
/// <param name="Task">What the run works on.</param>
/// <param name="Client">The client that started the run.</param>
public sealed record RunStartedEvent(long Sequence, DateTimeOffset Time, string Run, SessionTask Task, string Client)
    : SessionEvent(Sequence, Time, Run)
{
    /// <summary>
    /// Gets which message the run answers; <see langword="null"/> for a run that is not part of a conversation.
    /// </summary>
    public SessionMessage? Message { get; init; }
}
