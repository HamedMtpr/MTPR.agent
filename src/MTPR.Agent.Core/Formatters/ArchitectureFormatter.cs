using System.Globalization;
using System.Text;
using MTPR.Agent.Core.Models.Knowledge;

namespace MTPR.Agent.Core.Formatters;

/// <summary>
/// Renders the structure of a workspace as text for the language model.
/// </summary>
internal static class ArchitectureFormatter
{
    private const string listSeparator = ", ";

    /// <param name="overview">The structure to render.</param>
    /// <param name="detailed">
    /// Whether the namespaces of test code and the namespaces that every namespace imports are listed as well.
    /// </param>
    /// <returns>The description, or an empty string for a workspace without projects and namespaces.</returns>
    public static string Format(ArchitectureOverview overview, bool detailed)
    {
        var builder = new StringBuilder();
        var namespaces = overview.Namespaces.Where(summary => detailed || !summary.IsTestCode).ToList();

        appendHeading(builder, "Projects, dependencies first:", overview.Projects.Count);

        foreach (var project in overview.Projects)
        {
            builder.Append(CultureInfo.InvariantCulture, $"- {project.Name} ({project.Kind}");
            appendList(builder, listSeparator, project.TargetFrameworks);
            builder.AppendLine(CultureInfo.InvariantCulture, $") at {project.Path}");
            appendLine(builder, "  depends on: ", project.Dependencies);
            appendLine(builder, "  packages: ", project.Packages);
        }

        appendLine(builder, "Dependency cycle: ", overview.Cycle, " -> ");
        appendHeading(builder, "Namespaces:", namespaces.Count);

        foreach (var summary in namespaces)
        {
            builder.Append(CultureInfo.InvariantCulture, $"- {summary.Name}: {summary.Types} types");
            appendList(builder, " in ", summary.Projects);
            appendList(builder, "; uses ", detailed ? summary.Uses : []);
            builder.AppendLine();
        }

        return builder.ToString().TrimEnd();
    }

    private static void appendHeading(StringBuilder builder, string heading, int count)
    {
        if (count > 0)
        {
            builder.AppendLine(heading);
        }
    }

    private static void appendLine(StringBuilder builder, string label, IReadOnlyList<string> values, string separator = listSeparator)
    {
        if (values.Count > 0)
        {
            builder.Append(label).AppendLine(string.Join(separator, values));
        }
    }

    private static void appendList(StringBuilder builder, string label, IReadOnlyList<string> values)
    {
        if (values.Count > 0)
        {
            builder.Append(label).Append(string.Join(listSeparator, values));
        }
    }
}
