using System.Text;

namespace MTPR.Agent.Core.Paths;

/// <summary>
/// Finds the name of a file or of a directory in the way in which the directory above it keeps the name. Where the file system does not tell the
/// cases of letters apart, one entry is found by many names, and only the list of its directory says which one it has.
/// </summary>
/// <remarks>
/// The answer is that of the file system and not a rule of the operating system: macOS has drives of both kinds, and on Windows and Linux even a
/// single directory can differ from the others of its drive. A directory that nobody may list shows no names, so two ways to write a name count
/// as two entries of it.
/// </remarks>
internal static class EntryName
{
    // A hidden entry has a name like every other one.
    private static readonly EnumerationOptions everyEntry = new() { AttributesToSkip = FileAttributes.None };

    /// <returns>The names that a directory keeps. There are none when it does not exist and when nobody may list it.</returns>
    public static IReadOnlySet<string> ListIn(string directory)
    {
        try
        {
            return Directory.EnumerateFileSystemEntries(directory, "*", everyEntry).Select(entry => Path.GetFileName(entry)).ToHashSet(StringComparer.Ordinal);
        }
        catch (IOException)
        {
            return new HashSet<string>();
        }
    }

    /// <param name="directory">The full path of the directory.</param>
    /// <param name="name">The name as it is written.</param>
    /// <param name="names">The names that the directory keeps.</param>
    /// <returns>The name of the entry as its directory keeps it. A name that finds no entry, or one that the directory does not show, stays as it is written.</returns>
    public static string AsKept(string directory, string name, IReadOnlySet<string> names)
    {
        if (names.Contains(name) || !Path.Exists(Path.Join(directory, name)))
        {
            return name;
        }

        var written = comparable(name);

        // Two names can differ in nothing but the form of an accented letter and still be two entries. Then the one in the form as written is meant.
        return names
            .Where(kept => comparable(kept).Equals(written, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(kept => kept.Equals(name, StringComparison.OrdinalIgnoreCase))
            .FirstOrDefault(name);
    }

    /// <summary>
    /// Determines whether two names find one entry of a directory. Only for names that are alike the file system is asked.
    /// </summary>
    /// <param name="directory">The full path of the directory.</param>
    /// <param name="name">One name.</param>
    /// <param name="other">The other name.</param>
    public static bool AreOne(string directory, string name, string other)
    {
        if (!comparable(name).Equals(comparable(other), StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var names = ListIn(directory);

        return AsKept(directory, name, names) == AsKept(directory, other, names);
    }

    // macOS finds a name also when an accented letter is written in the other one of its two forms. The way through UTF-8 replaces what is no
    // letter at all: Windows allows half of a surrogate pair in a name, which the normalization refuses.
    private static string comparable(string name) => Encoding.UTF8.GetString(Encoding.UTF8.GetBytes(name)).Normalize();
}
