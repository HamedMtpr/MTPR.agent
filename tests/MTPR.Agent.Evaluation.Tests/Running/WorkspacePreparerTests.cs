using System.ComponentModel;
using System.Xml.Linq;
using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Runners;
using MTPR.Agent.Evaluation.Running;
using MTPR.Agent.Evaluation.Scenarios;
using MTPR.Agent.Evaluation.Tests.TestDoubles;

namespace MTPR.Agent.Evaluation.Tests.Running;

public sealed class WorkspacePreparerTests : EvaluationTest
{
    private readonly ProcessCommandRunner commands = new();

    private RunLayout layout => new(PathOf("runs", "sample"));

    private Scenario scenario => new() { Name = "sample", Directory = PathOf("scenarios", "sample") };

    [Fact]
    public async Task Prepare_Should_CopyTheScenarioIntoAWorkspaceOfItsOwn_AndCommitIt()
    {
        WriteScenario("sample", "{}", ("README.md", "# Sample\n"), ("src/App/Greeter.cs", "class Greeter;\n"));
        Write("scenarios/sample/knowledge/handbook.md", "# Handbook\n");
        Write("scenarios/sample/hidden/tests/AcceptanceTests.cs", "class AcceptanceTests;\n");

        var baseline = await new WorkspacePreparer(commands, new Dictionary<string, string>()).PrepareAsync(scenario, layout, Token);

        // The agent gets the repository of the scenario and nothing else of it: neither its description nor the tests that check its work.
        filesOf(layout.Workspace).Should().Equal("README.md", "src/App/Greeter.cs");
        File.ReadAllText(Path.Combine(layout.Workspace, "src", "App", "Greeter.cs")).Should().Be("class Greeter;\n");
        File.ReadAllText(Path.Combine(layout.Knowledge, "handbook.md")).Should().Be("# Handbook\n");

        // The workspace is a repository with one commit, which holds the scenario as the agent finds it. The agent reads the history
        // for the model, so the commit says nothing of a scenario: it looks like the first commit of any repository.
        baseline.Should().MatchRegex("^[0-9a-f]{40}$");
        (await gitAsync("log", "--format=%H %an <%ae> %s")).Trim().Should().Be($"{baseline} Developer <developer@example.invalid> Initial commit");
        (await gitAsync("status", "--porcelain")).Should().BeEmpty();
        (await gitAsync("ls-files")).Split('\n', StringSplitOptions.RemoveEmptyEntries).Should().Equal("README.md", "src/App/Greeter.cs");
    }

    [Fact]
    public async Task Prepare_Should_CloseTheDirectoryOfTheRunOff_FromTheBuildFilesAboveIt()
    {
        WriteScenario("sample", "{}", ("README.md", "# Sample\n"));

        var packages = PathOf("packages & more");

        await new WorkspacePreparer(commands, new Dictionary<string, string> { ["NUGET_PACKAGES"] = packages }).PrepareAsync(scenario, layout, Token);

        // The packages come from the cache of the machine alone, and no build file of a directory above the run is read.
        var sources = XDocument.Load(Path.Combine(layout.Root, "NuGet.Config")).Root!;

        sources.Element("packageSources")!.Elements().Select(element => element.Name.LocalName).Should().Equal("clear", "add");
        sources.Element("packageSources")!.Element("add")!.Attribute("value")!.Value.Should().Be(packages);
        sources.Element("auditSources")!.Elements().Select(element => element.Name.LocalName).Should().Equal("clear");

        foreach (var name in new[] { "Directory.Build.props", "Directory.Build.targets", "Directory.Packages.props" })
        {
            File.ReadAllText(Path.Combine(layout.Root, name)).Should().Be("<Project />\n");
        }

        Directory.Exists(layout.Knowledge).Should().BeFalse("the scenario has no documentation outside of its workspace");
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData(null)]
    public async Task Prepare_Should_UseTheCacheOfTheUser_WhenTheEnvironmentNamesNone(string? named)
    {
        WriteScenario("sample", "{}", ("README.md", "# Sample\n"));

        Dictionary<string, string> environment = named is null ? [] : new() { ["NUGET_PACKAGES"] = named };

        await new WorkspacePreparer(commands, environment).PrepareAsync(scenario, layout, Token);

        var expected = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".nuget", "packages");

        XDocument.Load(Path.Combine(layout.Root, "NuGet.Config")).Descendants("add").Single().Attribute("value")!.Value.Should().Be(expected);
    }

    [Fact]
    public async Task Prepare_Should_RefuseADirectoryThatHoldsSomething()
    {
        WriteScenario("sample", "{}", ("README.md", "# Sample\n"));
        Write("runs/sample/result.json", "{}");

        var prepare = () => new WorkspacePreparer(commands, new Dictionary<string, string>()).PrepareAsync(scenario, layout, Token);

        (await prepare.Should().ThrowAsync<EvaluationException>()).WithMessage(
            $"The directory '{layout.Root}' is not empty. Every run needs a directory of its own: name another directory for the runs, or remove the run that it holds.");
    }

    [Fact]
    public async Task Prepare_Should_UseADirectoryThatExistsAndIsEmpty()
    {
        WriteScenario("sample", "{}", ("README.md", "# Sample\n"));
        Directory.CreateDirectory(layout.Root);

        var baseline = await new WorkspacePreparer(commands, new Dictionary<string, string>()).PrepareAsync(scenario, layout, Token);

        baseline.Should().HaveLength(40);
    }

    [Fact]
    public async Task Prepare_Should_SayWhatGitAnswered_WhenGitFails()
    {
        WriteScenario("sample", "{}", ("README.md", "# Sample\n"));

        ScriptedCommandRunner failing = new(command => command.Arguments[0] == "commit"
            ? new CommandResult(1, "error: unable to write the index\n")
            : new CommandResult(0, string.Empty));

        var prepare = () => new WorkspacePreparer(failing, new Dictionary<string, string>()).PrepareAsync(scenario, layout, Token);

        (await prepare.Should().ThrowAsync<EvaluationException>()).WithMessage(
            $"Git could not prepare the workspace '{layout.Workspace}' ('git commit --quiet --message Initial commit'): error: unable to write the index");
        failing.Commands.Select(command => command.Arguments[0]).Should().Equal("init", "config", "config", "config", "config", "add", "commit");
    }

    [Fact]
    public async Task Prepare_Should_SayThatGitIsNeeded_WhenGitCannotBeStarted()
    {
        WriteScenario("sample", "{}", ("README.md", "# Sample\n"));

        var missing = Substitute.For<ICommandRunner>();

        missing.RunAsync(default!, default!, default!, Token).ReturnsForAnyArgs<Task<CommandResult>>(_ => throw new Win32Exception("The system cannot find the file specified."));

        var prepare = () => new WorkspacePreparer(missing, new Dictionary<string, string>()).PrepareAsync(scenario, layout, Token);

        (await prepare.Should().ThrowAsync<EvaluationException>())
            .WithMessage("Git could not be started: The system cannot find the file specified. The evaluation needs Git and the .NET SDK on the path.")
            .WithInnerException<Win32Exception>();
    }

    private async Task<string> gitAsync(params string[] arguments) =>
        (await commands.RunAsync("git", arguments, layout.Workspace, Token)).Output.ReplaceLineEndings("\n");

    private static List<string> filesOf(string directory) =>
    [
        .. Directory.EnumerateFiles(directory, "*", SearchOption.AllDirectories)
            .Select(file => Path.GetRelativePath(directory, file).Replace('\\', '/'))
            .Where(file => !file.StartsWith(".git/", StringComparison.Ordinal))
            .Order(StringComparer.Ordinal),
    ];
}
