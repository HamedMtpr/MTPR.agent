namespace MTPR.Agent.Core.Models.Knowledge;

/// <summary>
/// How a name is used at a place in the source code.
/// </summary>
public enum SymbolReferenceRole
{
    /// <summary>The place declares something with the name.</summary>
    Declaration,

    /// <summary>The place calls a method with the name.</summary>
    Call,

    /// <summary>The place creates an object of a type with the name.</summary>
    Creation,

    /// <summary>The place names a type, for example as the type of a variable, as a base type or as an attribute.</summary>
    Type,

    /// <summary>The place uses the name in another way, for example it reads a property or names a namespace.</summary>
    Use,
}
