namespace MTPR.Agent.Core.Models.Extensions;

/// <summary>
/// An extension directory that was found but cannot be used.
/// </summary>
/// <param name="Directory">The absolute directory of the extension.</param>
/// <param name="Reason">Why the extension was rejected.</param>
public sealed record RejectedExtension(string Directory, string Reason);
