using MTPR.Agent.Core.Paths;

namespace MTPR.Agent.Core.Engineering;

/// <summary>
/// Finds where the version of a package is written: at the place that gives it to the package, or where the workspace sets the MSBuild property that holds it.
/// </summary>
/// <remarks>
/// The files are read and not evaluated. So a property is followed only when it is the whole version and every file that can set it gives it a plain value.
/// </remarks>
/// <param name="definitions">The places where the files of the workspace set a property.</param>
internal sealed class PackageVersionPlaces(IEnumerable<PropertyDefinition> definitions)
{
    // The case of a letter does not matter in the name of a property.
    private readonly ILookup<string, PropertyDefinition> definitions =
        definitions.ToLookup(definition => $"$({definition.Name})", StringComparer.OrdinalIgnoreCase);

    /// <param name="declaration">A place that gives a version to a package.</param>
    /// <returns>The places where the version is written in plain text; empty when the files do not show them.</returns>
    public IReadOnlyList<PackageDeclaration> Of(PackageDeclaration declaration)
    {
        if (!declaration.UsesProperty)
        {
            return [declaration];
        }

        var places = definitions[declaration.Version]
            .Where(definition => canSet(definition.File, declaration.File))
            .Select(definition => new PackageDeclaration(definition.File, definition.Name, declaration.Name, definition.Value, definition.Position))
            .Where(place => place.HasVersion)
            .ToList();

        return places.Exists(place => place.UsesProperty) ? [] : places;
    }

    // MSBuild evaluates every project on its own, with the files that it imports. So no project knows what another one sets.
    private static bool canSet(string definingFile, string file) =>
        definingFile == file || !RepositoryPath.IsProject(definingFile) || !RepositoryPath.IsProject(file);
}
