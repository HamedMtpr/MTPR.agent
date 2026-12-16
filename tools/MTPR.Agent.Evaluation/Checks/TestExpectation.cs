namespace MTPR.Agent.Evaluation.Checks;

/// <summary>
/// What a check expects of a test run.
/// </summary>
internal enum TestExpectation
{
    /// <summary>
    /// Every test passes.
    /// </summary>
    Pass,

    /// <summary>
    /// At least one test fails. This is the check of generated tests: they run against code with a defect, and they have to notice it.
    /// </summary>
    Fail,
}
