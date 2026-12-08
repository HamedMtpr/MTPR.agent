namespace MTPR.Agent.Core.Models.Coding;

/// <summary>
/// The title and the description of a pull request that was prepared for the changes of a task.
/// </summary>
/// <param name="Title">The title of the pull request.</param>
/// <param name="Body">The description in Markdown.</param>
public sealed record PullRequestDraft(string Title, string Body);
