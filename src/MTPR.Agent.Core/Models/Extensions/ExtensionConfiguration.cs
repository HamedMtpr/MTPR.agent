using System.Text.Json;

namespace MTPR.Agent.Core.Models.Extensions;

/// <summary>
/// What the user configured for one extension.
/// </summary>
/// <param name="Enabled">Whether the extension may be started.</param>
/// <param name="Settings">The settings of the extension as a JSON object.</param>
public sealed record ExtensionConfiguration(bool Enabled, JsonElement Settings)
{
    /// <summary>
    /// Gets the configuration of an extension that the user did not configure: enabled, without settings.
    /// </summary>
    public static ExtensionConfiguration Default { get; } = new(true, JsonElement.Parse("{}"));

    /// <summary>
    /// Returns a text that omits the settings, because settings may contain secrets and this text may be logged.
    /// </summary>
    /// <returns>The name of the type and the enabled flag.</returns>
    public override string ToString() => $"{nameof(ExtensionConfiguration)} {{ {nameof(Enabled)} = {Enabled} }}";
}
