using System.ComponentModel;
using System.Xml.Linq;
using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Evaluation.Scenarios;

namespace MTPR.Agent.Evaluation.Running;

/// <summary>
/// Prepares the directory of a run: the repository of the scenario is copied into a workspace of its own and committed,
/// so that every run starts from the same commit and the agent never touches the files of the scenario.
/// </summary>
/// <param name="commands">Runs Git, outside of the sandbox of the agent: the host prepares the repository, not the agent.</param>
/// <param name="environment">The environment variables of the host, which say where the packages of the machine are kept.</param>
internal sealed class WorkspacePreparer(ICommandRunner commands, IReadOnlyDictionary<string, string> environment)
{
    private const string packagesVariable = "NUGET_PACKAGES";
    private const string emptyProject = "<Project />\n";

    // Neither the name of the user nor a signature of the machine is needed for the commit, and the files keep their line ends.
    // The agent reads the history of its repository, and what it reads reaches the model. The commit therefore looks like the first commit
    // of any repository: neither its author nor its message says that the repository is a scenario.
    private static readonly string[][] repositorySteps =
    [
        ["init", "--quiet"],
        ["config", "user.name", "Developer"],
        ["config", "user.email", "developer@example.invalid"],
        ["config", "commit.gpgsign", "false"],
        ["config", "core.autocrlf", "false"],
        ["add", "--all"],
        ["commit", "--quiet", "--message", "Initial commit"],
    ];

    /// <summary>
    /// Creates the directory of a run with its workspace.
    /// </summary>
    /// <param name="scenario">The scenario that is about to run.</param>
    /// <param name="layout">The directories of the run.</param>
    /// <param name="cancellationToken">Cancels the preparation.</param>
    /// <returns>The commit that holds the workspace as the agent finds it.</returns>
    /// <exception cref="EvaluationException">The directory already holds something, or Git cannot be used.</exception>
    public async Task<string> PrepareAsync(Scenario scenario, RunLayout layout, CancellationToken cancellationToken)
    {
        layout.EnsureUnused();
        Directory.CreateDirectory(layout.Root);
        closeOff(layout.Root);
        FileTree.Copy(scenario.WorkspaceDirectory, layout.Workspace, []);

        if (Directory.Exists(scenario.KnowledgeDirectory))
        {
            FileTree.Copy(scenario.KnowledgeDirectory, layout.Knowledge, []);
        }

        foreach (var arguments in repositorySteps)
        {
            await gitAsync(arguments, layout.Workspace, cancellationToken);
        }

        return (await gitAsync(["rev-parse", "HEAD"], layout.Workspace, cancellationToken)).Trim();
    }

    // The build of a workspace reads the files of the directories above it. The directory of a run answers every such question itself,
    // so a run builds in the same way wherever its directory lies, also inside of another repository.
    private void closeOff(string root)
    {
        var packages = environment.GetValueOrDefault(packagesVariable);

        if (string.IsNullOrWhiteSpace(packages))
        {
            packages = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".nuget", "packages");
        }

        // The packages come from the cache of the machine, which the build of this repository filled. A run needs no network for them,
        // and a package that the agent adds on its own is not found.
        XDocument sources = new(new XElement(
            "configuration",
            new XElement("packageSources", new XElement("clear"), new XElement("add", new XAttribute("key", "cache"), new XAttribute("value", packages))),
            new XElement("auditSources", new XElement("clear"))));

        File.WriteAllText(Path.Combine(root, "NuGet.Config"), $"{sources}\n");

        foreach (var name in new[] { "Directory.Build.props", "Directory.Build.targets", "Directory.Packages.props" })
        {
            File.WriteAllText(Path.Combine(root, name), emptyProject);
        }
    }

    private async Task<string> gitAsync(string[] arguments, string workspace, CancellationToken cancellationToken)
    {
        try
        {
            var result = await commands.RunAsync("git", arguments, workspace, cancellationToken);

            return result.ExitCode == 0
                ? result.Output
                : throw new EvaluationException($"Git could not prepare the workspace '{workspace}' ('git {string.Join(' ', arguments)}'): {Texts.Tail(result.Output)}");
        }
        catch (Win32Exception exception)
        {
            throw new EvaluationException($"Git could not be started: {exception.Message} The evaluation needs Git and the .NET SDK on the path.", exception);
        }
    }
}
