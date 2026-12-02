using System.Text.RegularExpressions;
using MTPR.Agent.Core.Abstractions.Coding;
using MTPR.Agent.Core.Models.Coding;

namespace MTPR.Agent.Core.Parsers;

/// <summary>
/// Reads MSBuild and compiler diagnostics such as <c>File.cs(1,2): error CS1002: message</c>.
/// </summary>
public sealed partial class BuildDiagnosticParser : IBuildDiagnosticParser
{
    /// <inheritdoc />
    public IReadOnlyList<BuildDiagnostic> Parse(string output)
    {
        ArgumentNullException.ThrowIfNull(output);

        return
        [
            .. output
                .Split('\n')
                .Select(line => diagnosticPattern().Match(line.TrimEnd('\r')))
                .Where(match => match.Success)
                .Select(toDiagnostic)
                .Distinct()
        ];
    }

    [GeneratedRegex(
        @"^\s*(?<file>.+?)(?:\((?<line>\d+)(?:,(?<column>\d+))?[^)]*\))?\s*:\s+(?<severity>error|warning)\s+(?<code>\w+):\s+(?<message>.*?)(?:\s+\[[^\]]+\])?\s*$")]
    private static partial Regex diagnosticPattern();

    private static BuildDiagnostic toDiagnostic(Match match) =>
        new(
            match.Groups["file"].Value,
            toNumber(match.Groups["line"]),
            toNumber(match.Groups["column"]),
            match.Groups["severity"].Value,
            match.Groups["code"].Value,
            match.Groups["message"].Value);

    private static int toNumber(Group group) =>
        group.Success ? int.Parse(group.Value, System.Globalization.CultureInfo.InvariantCulture) : 0;
}
