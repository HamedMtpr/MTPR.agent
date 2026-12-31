using System.Text.Json;
using System.Text.Json.Serialization;
using MTPR.Agent.Core.Abstractions.Engineering;
using MTPR.Agent.Core.Models.Coding;
using MTPR.Agent.Core.Models.Engineering;
using MTPR.Agent.Core.Validators;

namespace MTPR.Agent.Core.Engineering;

/// <summary>
/// Keeps every checkpoint in a JSON file of its own, named after the task. A file is replaced as a whole,
/// so an interrupted write leaves the earlier checkpoint. A file that cannot be understood fails the search for its task
/// and is left out of the list. The store does not coordinate with other processes; one process works on a task at a time.
/// </summary>
/// <param name="directory">The directory of the checkpoint files. It is created when the first checkpoint is saved.</param>
public sealed class FileTaskCheckpointStore(string directory) : ITaskCheckpointStore
{
    private const int currentVersion = 1;
    private const string extension = ".json";
    private const string temporarySuffix = ".tmp";

    private static readonly JsonSerializerOptions serializerOptions = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
        Converters = { new JsonStringEnumConverter(namingPolicy: null, allowIntegerValues: false) }
    };

    private readonly string directoryPath = resolveDirectory(directory);

    /// <inheritdoc />
    public async Task SaveAsync(TaskCheckpoint checkpoint, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(checkpoint);

        var path = pathOf(checkpoint.Id);
        var temporary = $"{path}{temporarySuffix}";

        Directory.CreateDirectory(directoryPath);

        await using (var stream = File.Create(temporary))
        {
            await JsonSerializer.SerializeAsync(stream, new TaskCheckpointDocument(currentVersion, checkpoint), serializerOptions, cancellationToken);
        }

        File.Move(temporary, path, overwrite: true);
    }

    /// <inheritdoc />
    public async Task<TaskCheckpoint?> FindAsync(string taskId, CancellationToken cancellationToken)
    {
        var path = pathOf(taskId);

        if (!File.Exists(path))
        {
            return null;
        }

        var (checkpoint, problem) = await readAsync(path, cancellationToken);

        return checkpoint ?? throw new InvalidDataException($"The checkpoint file '{path}' cannot be understood: {problem}");
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<TaskCheckpoint>> ListAsync(CancellationToken cancellationToken)
    {
        if (!Directory.Exists(directoryPath))
        {
            return [];
        }

        List<TaskCheckpoint> checkpoints = [];

        foreach (var path in Directory.EnumerateFiles(directoryPath, $"*{extension}"))
        {
            var (checkpoint, _) = await readAsync(path, cancellationToken);

            if (checkpoint is not null)
            {
                checkpoints.Add(checkpoint);
            }
        }

        return [.. checkpoints.OrderByDescending(checkpoint => checkpoint.UpdatedAt).ThenBy(checkpoint => checkpoint.Id, StringComparer.Ordinal)];
    }

    /// <returns>The checkpoint, or the reason why the file cannot be used.</returns>
    private static async Task<(TaskCheckpoint? Checkpoint, string Problem)> readAsync(string path, CancellationToken cancellationToken)
    {
        TaskCheckpointDocument? document;

        try
        {
            await using var stream = File.OpenRead(path);

            document = await JsonSerializer.DeserializeAsync<TaskCheckpointDocument>(stream, serializerOptions, cancellationToken);
        }
        catch (JsonException exception)
        {
            return (null, exception.Message);
        }

        if (document is not { Version: currentVersion })
        {
            return (null, "The file does not contain a checkpoint of a known version.");
        }

        // The file is named after its task, so a file that names another task was copied or renamed by hand.
        return document.Task.Id == Path.GetFileNameWithoutExtension(path) && isComplete(document.Task)
            ? (document.Task, string.Empty)
            : (null, "The file does not contain the complete checkpoint of the task that it is named after.");
    }

    private static bool isComplete(TaskCheckpoint task) =>
        Enum.IsDefined(task.Kind)
        && !task.Plan.Contains(null!)
        && !task.ChangedPaths.Contains(null!)
        && !task.PackageUpgrades.Contains(null!)
        && task.TestRuns.All(isComplete);

    // When it reads a stream, the serializer does not refuse null for a property that the constructor leaves out, and the identities are one.
    private static bool isComplete(TestRunRecord? run) =>
        run is { FailedIdentities: not null } && !run.FailedTests.Contains(null!) && !run.FailedIdentities.Contains(null!);

    private string pathOf(string taskId) =>
        TaskIdValidator.IsValid(taskId)
            ? Path.Combine(directoryPath, $"{taskId}{extension}")
            : throw new ArgumentException($"A task identifier consists of {TaskIdValidator.ExpectedFormat}.", nameof(taskId));

    private static string resolveDirectory(string directory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);

        return Path.GetFullPath(directory);
    }
}
