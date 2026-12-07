namespace MTPR.Agent.Core.Models.Extensions;

/// <summary>
/// A context section together with the extension that provided it.
/// </summary>
/// <param name="ExtensionId">Identifier of the extension that provided the section.</param>
/// <param name="Title">Heading of the section on a single line.</param>
/// <param name="Content">The text of the section, within the configured limits.</param>
public sealed record ExtensionContextSection(string ExtensionId, string Title, string Content);
