namespace MTPR.Agent.Client;

/// <summary>
/// Why the service refused a request.
/// </summary>
/// <param name="Error">What is wrong, in words for the user.</param>
public sealed record ErrorInfo(string Error);
