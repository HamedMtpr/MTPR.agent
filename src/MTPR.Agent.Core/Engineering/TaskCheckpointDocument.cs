using MTPR.Agent.Core.Models.Engineering;

namespace MTPR.Agent.Core.Engineering;

/// <summary>
/// The content of a checkpoint file.
/// </summary>
/// <param name="Version">The version of the file format.</param>
/// <param name="Task">The saved state of the task.</param>
internal sealed record TaskCheckpointDocument(int Version, TaskCheckpoint Task);
