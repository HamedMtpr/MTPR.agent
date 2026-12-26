using System.Text.Json.Nodes;

namespace MTPR.Agent.Core.Configuration;

/// <summary>
/// Changes single settings among the ones that somebody made before, so that two changes that come from two places do not undo each other:
/// each one names only what it changes, and whoever keeps the settings applies the changes one after the other. The changes have the form
/// of a configuration file, as a JSON Merge Patch (RFC 7396) describes it: a section is changed setting by setting, a single value and
/// a list are replaced as a whole, and <c>null</c> removes a setting, or a whole section.
/// </summary>
public static class ConfigurationPatch
{
    /// <summary>
    /// Applies changes to settings. Neither the settings nor the changes are touched.
    /// </summary>
    /// <param name="settings">The settings, in the form of a configuration file.</param>
    /// <param name="changes">The changes.</param>
    /// <returns>The settings after the changes. A section that would be empty is left out, so nothing is left of a setting that is removed.</returns>
    public static JsonObject Apply(JsonObject settings, JsonObject changes)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(changes);

        var changed = settings.DeepClone().AsObject();

        foreach (var (name, value) in changes)
        {
            var next = value is JsonObject section ? sectionOf(changed[name] as JsonObject ?? [], section) : value?.DeepClone();

            if (next is null)
            {
                changed.Remove(name);
            }
            else
            {
                changed[name] = next;
            }
        }

        return changed;
    }

    private static JsonObject? sectionOf(JsonObject settings, JsonObject changes)
    {
        var section = Apply(settings, changes);

        return section.Count > 0 ? section : null;
    }
}
