namespace MTPR.Agent.Hosting;

/// <summary>
/// Something that happened in a session. The events of a session are numbered in the order in which they happened,
/// so a client that lost its connection asks for the events after the last number that it saw.
/// </summary>
/// <param name="Sequence">The number of the event in its session, starting at 1.</param>
/// <param name="Time">When it happened.</param>
/// <param name="Run">The run that it belongs to.</param>
public abstract record SessionEvent(long Sequence, DateTimeOffset Time, string Run);
