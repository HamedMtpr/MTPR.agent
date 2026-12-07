using MTPR.Agent.Core.Models.Extensions;

namespace MTPR.Agent.Core.Options;

/// <summary>
/// Settings that control which extensions are started and how much they may contribute.
/// </summary>
public sealed class ExtensionOptions
{
    /// <summary>
    /// Default upper bound on the characters of context that one extension adds to a run.
    /// </summary>
    public const int DefaultMaxContextCharactersPerExtension = 8_000;

    /// <summary>
    /// Default upper bound on the characters of context that all extensions together add to a run.
    /// </summary>
    public const int DefaultMaxContextCharacters = 24_000;

    /// <summary>
    /// Gets the default time limit for loading, activating and deactivating an extension, and for one context provider call.
    /// </summary>
    public static readonly TimeSpan DefaultHookTimeout = TimeSpan.FromSeconds(30);

    /// <summary>
    /// Gets the default time limit for one call of an extension tool.
    /// </summary>
    public static readonly TimeSpan DefaultToolTimeout = TimeSpan.FromMinutes(5);

    private static readonly TimeSpan maxTimeout = TimeSpan.FromMilliseconds(uint.MaxValue - 1);

    /// <summary>
    /// Gets the absolute directories that contain one folder per extension, in order of precedence.
    /// </summary>
    public IReadOnlyList<string> Directories { get; }

    /// <summary>
    /// Gets what the user configured, by extension identifier.
    /// </summary>
    public IReadOnlyDictionary<string, ExtensionConfiguration> Configurations { get; }

    /// <summary>
    /// Gets the time limit for loading, activating and deactivating an extension, and for one context provider call.
    /// </summary>
    public TimeSpan HookTimeout { get; }

    /// <summary>
    /// Gets the time limit for one call of an extension tool.
    /// </summary>
    public TimeSpan ToolTimeout { get; }

    /// <summary>
    /// Gets the upper bound on the characters of context that one extension adds to a run.
    /// </summary>
    public int MaxContextCharactersPerExtension { get; }

    /// <summary>
    /// Gets the upper bound on the characters of context that all extensions together add to a run.
    /// </summary>
    public int MaxContextCharacters { get; }

    /// <summary>
    /// Gets the clock that measures the time limits.
    /// </summary>
    public TimeProvider TimeProvider { get; }

    /// <summary>
    /// Initializes the options.
    /// </summary>
    /// <param name="directories">Directories that contain one folder per extension, in order of precedence.</param>
    /// <param name="configurations">What the user configured, by extension identifier. Other extensions are enabled without settings.</param>
    /// <param name="hookTimeout">Time limit for loading, activating and deactivating an extension, and for one context provider call.</param>
    /// <param name="toolTimeout">Time limit for one call of an extension tool.</param>
    /// <param name="maxContextCharactersPerExtension">Upper bound on the characters of context that one extension adds to a run.</param>
    /// <param name="maxContextCharacters">Upper bound on the characters of context that all extensions together add to a run.</param>
    /// <param name="timeProvider">The clock that measures the time limits; the system clock when omitted.</param>
    public ExtensionOptions(
        IEnumerable<string> directories,
        IReadOnlyDictionary<string, ExtensionConfiguration>? configurations = null,
        TimeSpan? hookTimeout = null,
        TimeSpan? toolTimeout = null,
        int maxContextCharactersPerExtension = DefaultMaxContextCharactersPerExtension,
        int maxContextCharacters = DefaultMaxContextCharacters,
        TimeProvider? timeProvider = null)
    {
        ArgumentNullException.ThrowIfNull(directories);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxContextCharactersPerExtension, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxContextCharacters, 1);

        Directories = [.. directories.Select(toFullPath)];
        Configurations = configurations ?? new Dictionary<string, ExtensionConfiguration>();
        HookTimeout = validateTimeout(hookTimeout ?? DefaultHookTimeout, nameof(hookTimeout));
        ToolTimeout = validateTimeout(toolTimeout ?? DefaultToolTimeout, nameof(toolTimeout));
        MaxContextCharactersPerExtension = maxContextCharactersPerExtension;
        MaxContextCharacters = maxContextCharacters;
        TimeProvider = timeProvider ?? TimeProvider.System;
    }

    /// <summary>
    /// Returns what the user configured for an extension.
    /// </summary>
    /// <param name="id">Identifier of the extension.</param>
    /// <returns>The configuration, or <see cref="ExtensionConfiguration.Default"/> when the user configured nothing.</returns>
    public ExtensionConfiguration GetConfiguration(string id)
    {
        ArgumentNullException.ThrowIfNull(id);

        return Configurations.TryGetValue(id, out var configuration) ? configuration : ExtensionConfiguration.Default;
    }

    private static string toFullPath(string directory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);

        return Path.GetFullPath(directory);
    }

    private static TimeSpan validateTimeout(TimeSpan timeout, string name)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(timeout, TimeSpan.Zero, name);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(timeout, maxTimeout, name);

        return timeout;
    }
}
