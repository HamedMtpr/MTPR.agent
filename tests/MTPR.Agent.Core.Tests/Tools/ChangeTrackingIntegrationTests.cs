using MTPR.Agent.Core.Models.Coding;
using MTPR.Agent.Core.Reviewers;
using MTPR.Agent.Core.Runners;
using MTPR.Agent.Core.Tests.TestDoubles;
using MTPR.Agent.Core.Tools;

namespace MTPR.Agent.Core.Tests.Tools;

/// <summary>
/// Records what a command changes in a real Git repository. A build that a model starts with <c>run_command</c> writes its output,
/// which Git ignores; recorded as a change of the task, that output made every review and every coverage of the task impossible.
/// </summary>
public sealed class ChangeTrackingIntegrationTests : WorkspaceTestBase, IDisposable
{
    private readonly ProcessCommandRunner commands = new();

    public new void Dispose()
    {
        foreach (var file in Directory.EnumerateFiles(Root, "*", SearchOption.AllDirectories))
        {
            File.SetAttributes(file, FileAttributes.Normal);
        }

        base.Dispose();
    }

    [Fact]
    public async Task ACommand_Should_LeaveTheReviewOfTheTaskReadable_When_ItWritesWhatGitIgnores()
    {
        await createRepositoryAsync();
        var session = new CodingSession();
        var command = new WorkspaceChangingStubTool("run_command", () =>
        {
            File.WriteAllText(PathOf("src/Price.cs"), "class Price { int Value => 2; }\n");
            Directory.CreateDirectory(PathOf("src/obj/Debug"));
            File.WriteAllText(PathOf("src/obj/Debug/Price.dll"), "output of the build");
            File.WriteAllText(PathOf("build.log"), "a log that Git ignores");
            File.WriteAllText(PathOf("kept.log"), "a tracked file that the rules of Git would ignore\n");
        });
        var tool = new ChangeTrackingTool(command, session, Root, commands);

        await tool.ExecuteAsync(CreateCall("run_command", "{}"), TestContext.Current.CancellationToken);
        var input = await new ReviewChangeInputCollector(commands, session).CollectAsync(Root, TestContext.Current.CancellationToken);

        // What Git ignores is no change of the task; a tracked file is a change, whatever the rules of Git say about its name.
        session.ChangedPaths.Should().BeEquivalentTo("src/Price.cs", "kept.log");
        input.WorkingTreeDiff.Should().Contain("src/Price.cs").And.Contain("kept.log").And.NotContain("Price.dll");
        input.UntrackedFiles.Should().BeEmpty();
    }

    private async Task createRepositoryAsync()
    {
        Directory.CreateDirectory(PathOf("src"));
        await git("init");
        await git("config", "user.email", "test@example.invalid");
        await git("config", "user.name", "Test");
        await git("config", "core.autocrlf", "false");
        await File.WriteAllTextAsync(PathOf(".gitignore"), "obj/\n*.log\n", TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(PathOf("src/Price.cs"), "class Price { int Value => 1; }\n", TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(PathOf("kept.log"), "tracked\n", TestContext.Current.CancellationToken);
        await git("add", ".gitignore", "src/Price.cs");
        await git("add", "--force", "kept.log");
        await git("commit", "-m", "feat(price): add the price");
    }

    private async Task<string> git(params string[] arguments)
    {
        var result = await commands.RunAsync("git", arguments, Root, TestContext.Current.CancellationToken);

        result.ExitCode.Should().Be(0, result.Output);

        return result.Output;
    }
}
