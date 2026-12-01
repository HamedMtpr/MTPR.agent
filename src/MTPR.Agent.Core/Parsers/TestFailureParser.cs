using System.Text.RegularExpressions;
using MTPR.Agent.Core.Abstractions.Coding;
using MTPR.Agent.Core.Models.Coding;

namespace MTPR.Agent.Core.Parsers;

/// <summary>
/// Reads failed tests from <c>dotnet test</c> output.
/// </summary>
public sealed partial class TestFailureParser : ITestFailureParser
{
    private const int maxMessageLines = 5;

    /// <inheritdoc />
    public IReadOnlyList<TestFailure> Parse(string output)
    {
        ArgumentNullException.ThrowIfNull(output);

        var lines = output.Split('\n').Select(line => line.TrimEnd('\r')).ToArray();
        List<TestFailure> failures = [];

        for (var index = 0; index < lines.Length; index++)
        {
            var match = failedPattern().Match(lines[index]);

            if (match.Success)
            {
                failures.Add(new(match.Groups["name"].Value, readMessage(lines, index + 1)));
            }
        }

        return failures;
    }

    [GeneratedRegex(@"^\s*[Ff]ailed\s+(?<name>\S.*?)\s+(?:\[[^\]]*\]|\(\d+\s*ms\))\s*$")]
    private static partial Regex failedPattern();

    private static string readMessage(string[] lines, int start) =>
        string.Join(
            Environment.NewLine,
            lines
                .Skip(start)
                .Select(line => line.Trim())
                .SkipWhile(line => line.Length == 0 || line == "Error Message:")
                .TakeWhile(isMessageLine)
                .Take(maxMessageLines));

    private static bool isMessageLine(string line) =>
        line.Length > 0
        && line != "Stack Trace:"
        && !line.StartsWith("at ", StringComparison.Ordinal)
        && !line.StartsWith("Standard Output", StringComparison.Ordinal)
        && !failedPattern().IsMatch(line);
}
