namespace MTPR.Agent.Core.Options;

/// <summary>
/// Settings that control what the agent indexes, remembers and adds to the instructions of a run.
/// </summary>
public sealed class KnowledgeOptions
{
    /// <summary>
    /// Default upper bound on the files that one index reads.
    /// </summary>
    public const int DefaultMaxIndexedFiles = 2_000;

    /// <summary>
    /// Default upper bound on the size of an indexed file in bytes.
    /// </summary>
    public const long DefaultMaxFileBytes = 1_000_000;

    /// <summary>
    /// Default upper bound on the characters that one knowledge source adds to a run.
    /// </summary>
    public const int DefaultMaxContextCharactersPerSource = 6_000;

    /// <summary>
    /// Default upper bound on the characters that all knowledge sources together add to a run.
    /// </summary>
    public const int DefaultMaxContextCharacters = 16_000;

    /// <summary>
    /// Default upper bound on remembered entries.
    /// </summary>
    public const int DefaultMaxMemoryEntries = 200;

    /// <summary>
    /// Default upper bound on the documentation sections that are retrieved for a task.
    /// </summary>
    public const int DefaultMaxRetrievedSections = 3;

    /// <summary>
    /// Gets the absolute directories outside the workspace whose documentation is indexed as well.
    /// </summary>
    public IReadOnlyList<string> KnowledgeDirectories { get; }

    /// <summary>
    /// Gets the absolute path of the file that keeps the memory, or <see langword="null"/> when the agent has no memory.
    /// </summary>
    public string? MemoryFile { get; }

    /// <summary>
    /// Gets a value indicating whether documentation that matches the task is retrieved and added to the instructions of a run.
    /// </summary>
    public bool RetrieveKnowledgeForTask { get; }

    /// <summary>
    /// Gets the upper bound on the files that one index reads.
    /// </summary>
    public int MaxIndexedFiles { get; }

    /// <summary>
    /// Gets the upper bound on the size of an indexed file in bytes.
    /// </summary>
    public long MaxFileBytes { get; }

    /// <summary>
    /// Gets the upper bound on the characters that one knowledge source adds to a run.
    /// </summary>
    public int MaxContextCharactersPerSource { get; }

    /// <summary>
    /// Gets the upper bound on the characters that all knowledge sources together add to a run.
    /// </summary>
    public int MaxContextCharacters { get; }

    /// <summary>
    /// Gets the upper bound on remembered entries. The oldest entries are dropped first.
    /// </summary>
    public int MaxMemoryEntries { get; }

    /// <summary>
    /// Gets the upper bound on the documentation sections that are retrieved for a task.
    /// </summary>
    public int MaxRetrievedSections { get; }

    /// <summary>
    /// Gets the clock that dates the remembered entries.
    /// </summary>
    public TimeProvider TimeProvider { get; }

    /// <summary>
    /// Initializes the options.
    /// </summary>
    /// <param name="knowledgeDirectories">Directories outside the workspace whose documentation is indexed as well.</param>
    /// <param name="memoryFile">The file that keeps the memory; without it the agent has no memory.</param>
    /// <param name="retrieveKnowledgeForTask">Whether documentation that matches the task is added to the instructions of a run.</param>
    /// <param name="maxIndexedFiles">Upper bound on the files that one index reads.</param>
    /// <param name="maxFileBytes">Upper bound on the size of an indexed file in bytes.</param>
    /// <param name="maxContextCharactersPerSource">Upper bound on the characters that one knowledge source adds to a run.</param>
    /// <param name="maxContextCharacters">Upper bound on the characters that all knowledge sources together add to a run.</param>
    /// <param name="maxMemoryEntries">Upper bound on remembered entries.</param>
    /// <param name="maxRetrievedSections">Upper bound on the documentation sections that are retrieved for a task.</param>
    /// <param name="timeProvider">The clock that dates the remembered entries; the system clock when omitted.</param>
    public KnowledgeOptions(
        IEnumerable<string>? knowledgeDirectories = null,
        string? memoryFile = null,
        bool retrieveKnowledgeForTask = false,
        int maxIndexedFiles = DefaultMaxIndexedFiles,
        long maxFileBytes = DefaultMaxFileBytes,
        int maxContextCharactersPerSource = DefaultMaxContextCharactersPerSource,
        int maxContextCharacters = DefaultMaxContextCharacters,
        int maxMemoryEntries = DefaultMaxMemoryEntries,
        int maxRetrievedSections = DefaultMaxRetrievedSections,
        TimeProvider? timeProvider = null)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maxIndexedFiles, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxFileBytes, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxContextCharactersPerSource, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxContextCharacters, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxMemoryEntries, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxRetrievedSections, 1);

        KnowledgeDirectories = [.. (knowledgeDirectories ?? []).Select(toFullPath)];
        MemoryFile = memoryFile is null ? null : toFullPath(memoryFile);
        RetrieveKnowledgeForTask = retrieveKnowledgeForTask;
        MaxIndexedFiles = maxIndexedFiles;
        MaxFileBytes = maxFileBytes;
        MaxContextCharactersPerSource = maxContextCharactersPerSource;
        MaxContextCharacters = maxContextCharacters;
        MaxMemoryEntries = maxMemoryEntries;
        MaxRetrievedSections = maxRetrievedSections;
        TimeProvider = timeProvider ?? TimeProvider.System;
    }

    private static string toFullPath(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        return Path.GetFullPath(path);
    }
}
