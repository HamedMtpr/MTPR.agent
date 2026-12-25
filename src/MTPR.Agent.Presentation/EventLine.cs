namespace MTPR.Agent.Presentation;

/// <summary>
/// One line of the live display of a run: something that the run did, or that happened to it.
/// </summary>
/// <param name="Time">When it happened, as a time of the day of the user.</param>
/// <param name="Step">The iteration of the loop of the agent in which it happened; empty for what is no step of the agent.</param>
/// <param name="Kind">What happened, such as <c>Tool completed</c> or <c>Approval requested</c>.</param>
/// <param name="Text">The details, in the words of the agent or of the service.</param>
/// <param name="IsProblem">Whether the line reports something that did not go as the agent wanted: a denial, a retry, a warning or a failure.</param>
public sealed record EventLine(string Time, string Step, string Kind, string Text, bool IsProblem);
