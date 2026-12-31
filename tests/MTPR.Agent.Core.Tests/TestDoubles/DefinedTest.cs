namespace MTPR.Agent.Core.Tests.TestDoubles;

/// <summary>
/// One test in a result file: a result, and the definition that says which test it is.
/// </summary>
/// <param name="Name">The name that the result displays.</param>
/// <param name="Outcome">The outcome of the result.</param>
/// <param name="Id">The identifier of the definition that the result refers to.</param>
internal sealed record DefinedTest(string Name, string Outcome, string Id)
{
    /// <summary>
    /// Gets the full path of the test assembly.
    /// </summary>
    public required string Assembly { get; init; }

    public string ClassName { get; init; } = "Shop.OrderTests";

    public string MethodName { get; init; } = "Refunds";

    /// <summary>
    /// Gets the name of the definition. A test framework that knew the test before the run gives it the name of the result.
    /// </summary>
    public string DefinedName { get; init; } = Name;

    /// <summary>
    /// Gets the results that the result sums up.
    /// </summary>
    public DefinedTest[] Rows { get; init; } = [];
}
