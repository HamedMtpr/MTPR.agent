using MTPR.Agent.Core.Models.Coding;

namespace MTPR.Agent.Core.Abstractions.Coding;

/// <summary>
/// Extracts failed tests from test output.
/// </summary>
public interface ITestFailureParser
{
    /// <summary>
    /// Parses test output.
    /// </summary>
    /// <param name="output">The text written by the test run.</param>
    /// <returns>The failed tests in the order they appear.</returns>
    IReadOnlyList<TestFailure> Parse(string output);
}
