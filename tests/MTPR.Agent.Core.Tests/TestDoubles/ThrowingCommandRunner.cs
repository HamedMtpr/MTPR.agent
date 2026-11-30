using System.ComponentModel;
using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Models;

namespace MTPR.Agent.Core.Tests.TestDoubles;

public sealed class ThrowingCommandRunner : ICommandRunner
{
    public Task<CommandResult> RunAsync(
        string fileName,
        IReadOnlyList<string> arguments,
        string workingDirectory,
        CancellationToken cancellationToken) =>
        throw new Win32Exception("git not found");
}
