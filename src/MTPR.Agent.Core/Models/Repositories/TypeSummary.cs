namespace MTPR.Agent.Core.Models.Repositories;

/// <summary>
/// A type declaration found in a source file.
/// </summary>
/// <param name="Name">The type name.</param>
/// <param name="Kind">The declaration kind: Class, Struct, Interface, Record, RecordStruct or Enum.</param>
/// <param name="Namespace">The containing namespace, empty for the global namespace.</param>
public sealed record TypeSummary(string Name, string Kind, string Namespace);
