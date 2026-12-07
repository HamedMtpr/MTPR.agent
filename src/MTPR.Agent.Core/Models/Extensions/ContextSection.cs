namespace MTPR.Agent.Core.Models.Extensions;

/// <summary>
/// One piece of knowledge for the instructions of a run.
/// </summary>
/// <param name="Title">Short heading of the section.</param>
/// <param name="Content">The text of the section.</param>
public sealed record ContextSection(string Title, string Content);
