namespace MTPR.Agent.Core.Exceptions;

/// <summary>
/// Raised when the host stops waiting for a call into an extension. A timeout that the extension reports itself is a different error.
/// </summary>
public sealed class ExtensionTimeoutException(string message) : TimeoutException(message);
