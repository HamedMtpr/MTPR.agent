namespace MTPR.Agent.Client;

/// <summary>
/// What a service did with a session that a client gave up.
/// </summary>
/// <param name="Closed">
/// Whether the session is closed now. It is <see langword="false"/> when somebody used the session, which then stays open with its runs, its
/// conversation and its settings.
/// </param>
public sealed record ReleaseInfo(bool Closed);
