using System.Buffers;
using MTPR.Agent.Core.Abstractions;

namespace MTPR.Agent.Core.Policies;

/// <summary>
/// Allows only commands whose executable is on an allow list and that do not chain other commands.
/// </summary>
/// <param name="allowedExecutables">Executable names that may run.</param>
public sealed class CommandAllowListPolicy(IEnumerable<string> allowedExecutables) : ICommandPolicy
{
    private static readonly SearchValues<char> shellOperators =
        SearchValues.Create(";&|<>`$\n\r");

    private readonly HashSet<string> allowList = createAllowList(allowedExecutables);

    /// <inheritdoc />
    public bool IsAllowed(string commandLine)
    {
        ArgumentNullException.ThrowIfNull(commandLine);

        if (commandLine.AsSpan().ContainsAny(shellOperators))
        {
            return false;
        }

        var executable = commandLine.
            Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).
            FirstOrDefault();

        return executable is not null && allowList.Contains(executable);
    }

    private static HashSet<string> createAllowList(IEnumerable<string> executables)
    {
        ArgumentNullException.ThrowIfNull(executables);

        return new(executables, StringComparer.OrdinalIgnoreCase);
    }
}
