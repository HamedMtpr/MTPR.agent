using MTPR.Agent.Core.Runners;
using MTPR.Agent.Core.Tests.Tools;

namespace MTPR.Agent.Core.Tests.Runners;

/// <summary>
/// Git starts programs that the files of a repository name. The agent writes files, in some modes without a question, and it reads the state of the
/// repository without one, so the reading must not start what a file of the workspace names.
/// </summary>
public sealed class GitSettingsTests : WorkspaceTestBase, IDisposable
{
    private const string onlyNamedRepositories = "safe.bareRepository=explicit";
    private const string noHooks = "core.hooksPath=/dev/null";

    private readonly ProcessCommandRunner runner = new();

    public new void Dispose()
    {
        foreach (var file in Directory.EnumerateFiles(Root, "*", SearchOption.AllDirectories))
        {
            File.SetAttributes(file, FileAttributes.Normal);
        }

        base.Dispose();
    }

    [Theory]
    [InlineData("status --short")]
    [InlineData("diff")]
    [InlineData("-c core.quotePath=false -c core.safecrlf=false diff --stat")]
    public void For_Should_SwitchTheHooksOff_When_TheCommandLooksAtTheFiles(string arguments)
    {
        GitSettings.For("git", arguments.Split(' ')).Should().Equal("-c", onlyNamedRepositories, "-c", noHooks);
    }

    [Theory]
    [InlineData("git", "commit -m diff")]
    [InlineData("git", "add -- status")]
    [InlineData("git", "switch -c diff")]
    [InlineData("git", "log --oneline")]
    [InlineData("git", "-c")]
    [InlineData("GIT.exe", "commit -m status")]
    public void For_Should_KeepTheHooks_When_TheCommandIsAnother(string fileName, string arguments)
    {
        GitSettings.For(fileName, arguments.Split(' ')).Should().Equal("-c", onlyNamedRepositories);
    }

    [Theory]
    [InlineData("dotnet")]
    [InlineData("github")]
    public void For_Should_AddNothing_When_TheProgramIsAnother(string fileName)
    {
        GitSettings.For(fileName, ["status"]).Should().BeEmpty();
    }

    [Fact]
    public async Task RunAsync_Should_StartNothing_When_TheFilesOfTheWorkspaceLookLikeTheInsideOfARepository()
    {
        var started = PathOf("started.txt");

        // This is all that Git needs to take a directory for a repository, and the agent can write each of these files.
        await writeAsync("HEAD", "ref: refs/heads/main\n");
        await writeAsync("objects/readme.txt", "Nothing is here.\n");
        await writeAsync("refs/readme.txt", "Nothing is here.\n");
        await writeAsync(
            "config",
            "[core]\n\trepositoryformatversion = 0\n\tbare = false\n"
            + $"\tworktree = {slashed(Root)}\n\tfsmonitor = \"echo started > '{slashed(started)}'; true\"\n");

        var actual = await runner.RunAsync("git", ["status", "--short"], Root, TestContext.Current.CancellationToken);

        actual.ExitCode.Should().NotBe(0);
        actual.Output.Should().Contain("safe.bareRepository");
        File.Exists(started).Should().BeFalse();

        // The files do name a program. A command that names the directory as its repository starts it.
        await gitAsync("--git-dir=.", "status", "--short");
        File.Exists(started).Should().BeTrue();
    }

    [Theory]
    [InlineData("status")]
    [InlineData("diff")]
    public async Task RunAsync_Should_StartNoHookOfTheWorkingTree_When_GitLooksAtTheFiles(string operation)
    {
        var started = PathOf("started.txt");
        var hook = PathOf(".hooks/post-index-change");

        await gitAsync("init");
        await gitAsync("config", "core.hooksPath", ".hooks");
        await writeAsync("notes.txt", "one\n");
        await gitAsync("add", "notes.txt");
        await writeAsync(".hooks/post-index-change", $"#!/bin/sh\necho started > '{slashed(started)}'\n");

        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(hook, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }

        // A file with the same content and another time is looked at again, and Git writes down what it found.
        File.SetLastWriteTimeUtc(PathOf("notes.txt"), DateTime.UtcNow.AddHours(1));
        await gitAsync(operation);
        File.Exists(started).Should().BeFalse();

        // A command that changes the repository, which the user is asked for, runs the hooks that the repository has.
        await writeAsync("notes.txt", "two\n");
        await gitAsync("add", "notes.txt");
        File.Exists(started).Should().BeTrue();
    }

    private static string slashed(string path) => path.Replace('\\', '/');

    private async Task writeAsync(string path, string content)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(PathOf(path))!);
        await File.WriteAllTextAsync(PathOf(path), content, TestContext.Current.CancellationToken);
    }

    private async Task gitAsync(params string[] arguments)
    {
        var result = await runner.RunAsync("git", arguments, Root, TestContext.Current.CancellationToken);

        result.ExitCode.Should().Be(0, result.Output);
    }
}
