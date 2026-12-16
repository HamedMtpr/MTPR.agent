namespace MTPR.Agent.Core.Models.Coding;

/// <summary>
/// A search in the documentation that the agent made during a task, with what the search returned.
/// </summary>
/// <param name="Tool">The name of the tool that searched.</param>
/// <param name="Arguments">The arguments of the call as JSON on one line, shortened when they are long.</param>
/// <param name="Result">What the search returned, shortened when it is long.</param>
public sealed record DocumentationLookup(string Tool, string Arguments, string Result);
