namespace MTPR.Agent.Core.Models.Knowledge;

/// <summary>
/// Kind of a declaration in the symbol index.
/// </summary>
public enum CodeSymbolKind
{
    /// <summary>A class.</summary>
    Class,

    /// <summary>A struct.</summary>
    Struct,

    /// <summary>An interface.</summary>
    Interface,

    /// <summary>A record class.</summary>
    Record,

    /// <summary>A record struct.</summary>
    RecordStruct,

    /// <summary>An enum.</summary>
    Enum,

    /// <summary>A delegate.</summary>
    Delegate,

    /// <summary>A method.</summary>
    Method,

    /// <summary>A constructor.</summary>
    Constructor,

    /// <summary>A property.</summary>
    Property,

    /// <summary>A field or a constant.</summary>
    Field,

    /// <summary>An event.</summary>
    Event,

    /// <summary>A member of an enum.</summary>
    EnumMember,
}
