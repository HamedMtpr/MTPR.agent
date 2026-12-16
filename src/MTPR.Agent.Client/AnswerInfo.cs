namespace MTPR.Agent.Client;

/// <summary>
/// What became of an answer to a request for approval.
/// </summary>
/// <param name="Outcome"><c>accepted</c> when the answer decided the request.</param>
public sealed record AnswerInfo(string Outcome);
