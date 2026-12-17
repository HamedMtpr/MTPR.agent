namespace MTPR.Agent.Client;

/// <summary>
/// An answer to a request for approval.
/// </summary>
/// <param name="Approved">Whether the action is approved.</param>
public sealed record AnswerRequest(bool Approved);
