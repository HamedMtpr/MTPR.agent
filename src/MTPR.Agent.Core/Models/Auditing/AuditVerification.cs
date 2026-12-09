namespace MTPR.Agent.Core.Models.Auditing;

/// <summary>
/// Whether an audit log is complete and unchanged.
/// </summary>
/// <param name="IsValid">Whether every entry follows the entry before it and carries the hash of its own content.</param>
/// <param name="Entries">The number of entries that were found to be in order.</param>
/// <param name="LastHash">
/// The hash of the last entry that is in order; empty when there is none. A log is complete up to its end
/// when this is the hash that the writer reported after its last entry.
/// </param>
/// <param name="InvalidLine">The number of the first line that is not in order, starting with 1; <see langword="null"/> for a log that is valid.</param>
/// <param name="Problem">What is wrong with that line; empty for a log that is valid.</param>
public sealed record AuditVerification(bool IsValid, int Entries, string LastHash, int? InvalidLine, string Problem);
