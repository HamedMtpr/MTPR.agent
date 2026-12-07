using System.ComponentModel;
using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Abstractions.Repositories;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Models.Repositories;

namespace MTPR.Agent.Core.Analyzers;

/// <summary>
/// Reads the git state by running read-only git commands.
/// </summary>
public sealed class GitAnalyzer(ICommandRunner commandRunner) : IGitAnalyzer
{
    private const string recentCommitCount = "5";

    /// <inheritdoc />
    public async Task<GitInfo> AnalyzeAsync(string root, CancellationToken cancellationToken)
    {
        try
        {
            var branch = await runAsync(root, ["branch", "--show-current"], cancellationToken);

            if (branch.ExitCode != 0)
            {
                return GitInfo.NotRepository;
            }

            var status = await runAsync(root, ["status", "--porcelain"], cancellationToken);
            if (status.ExitCode != 0)
            {
                throw new InvalidOperationException($"Git status failed: {status.Output}");
            }
            var log = await runAsync(root, ["log", "--oneline", "-n", recentCommitCount], cancellationToken);

            return new(true, branch.Output.Trim(), status.Output.Trim().Length == 0, readCommits(log));
        }
        catch (Win32Exception)
        {
            return GitInfo.NotRepository;
        }
    }

    private static string[] readCommits(CommandResult log) =>
        log.ExitCode == 0
            ? log.Output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            : [];

    private Task<CommandResult> runAsync(string root, string[] arguments, CancellationToken cancellationToken) =>
        commandRunner.RunAsync("git", arguments, root, cancellationToken);
}
