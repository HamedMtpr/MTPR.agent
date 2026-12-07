namespace MTPR.Agent.Core.Models.Extensions;

/// <summary>
/// Where an extension is in its lifecycle.
/// </summary>
public enum ExtensionState
{
    /// <summary>The extension was started and its capabilities are available.</summary>
    Active,

    /// <summary>The configuration disables the extension, so its code was not loaded.</summary>
    Disabled,

    /// <summary>The extension was rejected or could not be started.</summary>
    Failed,

    /// <summary>The extension was stopped and its code was released.</summary>
    Deactivated,
}
