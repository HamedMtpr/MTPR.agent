using System.Text;
using MTPR.Agent.Core.Conversations;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Runners;
using MTPR.Agent.Core.Tests.TestDoubles;
using MTPR.Agent.Core.Tests.Tools;

namespace MTPR.Agent.Core.Tests.Conversations;

public sealed class WorkspaceStateReaderTests : WorkspaceTestBase, IDisposable
{
    private const string commit = "0123456789abcdef0123456789abcdef01234567";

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
    public async Task ReadAsync_Should_NameEveryFileThatIsNotAsInTheCommit()
    {
        await createRepositoryAsync();
        write("src/Changed.cs", "changed");
        write("src/Staged.cs", "staged");
        await git("add", "src/Staged.cs");
        write("src/New file.cs", "new");
        File.Delete(PathOf("src/Deleted.cs"));
        write("bin/Ignored.txt", "ignored");

        var actual = await readerOf(Root).ReadAsync(commit: null, TestContext.Current.CancellationToken);

        actual!.Commit.Should().Be((await git("rev-parse", "HEAD")).Trim());
        actual.Files.Keys.Should().BeEquivalentTo("src/Changed.cs", "src/Staged.cs", "src/New file.cs", "src/Deleted.cs");
        actual.Files["src/Deleted.cs"].Should().Be("missing");
        actual.Files.Values.Should().OnlyHaveUniqueItems();
    }

    [Fact]
    public async Task ChangedSince_Should_FindWhatChangedBetweenTwoStates_AndNothingThatWasCommitted()
    {
        await createRepositoryAsync();
        write("src/Changed.cs", "changed");
        write("src/Committed.cs", "committed");
        write("src/Staged.cs", "reverted later");
        var target = readerOf(Root);
        var before = await target.ReadAsync(commit: null, TestContext.Current.CancellationToken);

        await git("add", "src/Committed.cs");
        await git("commit", "-m", "a commit of the user");
        write("src/Changed.cs", "changed again");
        write("src/New.cs", "new");
        write("src/Staged.cs", "first");
        var after = await target.ReadAsync(before!.Commit, TestContext.Current.CancellationToken);

        after!.ChangedSince(before).Should().Equal("src/Changed.cs", "src/New.cs", "src/Staged.cs");
        before.ChangedSince(before).Should().BeEmpty();
    }

    [Fact]
    public async Task ReadAsync_Should_ReadTheWorkspace_When_ItIsAFolderOfTheRepository()
    {
        await createRepositoryAsync();
        write("Outside.cs", "outside");
        write("src/Changed.cs", "changed");
        write("src/New.cs", "new");

        var actual = await readerOf(PathOf("src")).ReadAsync(commit: null, TestContext.Current.CancellationToken);

        actual!.Files.Keys.Should().BeEquivalentTo("Changed.cs", "New.cs");
        actual.Files.Values.Should().NotContain("missing");
    }

    [Fact]
    public async Task ReadAsync_Should_LeaveOutARepositoryInsideTheWorkspace()
    {
        await createRepositoryAsync();
        write("other/File.cs", "a file of the other repository");
        await run(PathOf("other"), "init");

        var actual = await readerOf(Root).ReadAsync(commit: null, TestContext.Current.CancellationToken);

        actual!.Files.Should().BeEmpty();
    }

    [Fact]
    public async Task ReadAsync_Should_KnowNoState_When_ThereIsNoCommit()
    {
        await git("init");
        write("src/New.cs", "new");

        var actual = await readerOf(Root).ReadAsync(commit: null, TestContext.Current.CancellationToken);

        actual.Should().BeNull();
    }

    [Theory]
    [InlineData("rev-parse")]
    [InlineData("-c")]
    [InlineData("ls-files")]
    public async Task ReadAsync_Should_KnowNoState_When_GitFails(string failing)
    {
        var actual = await read(arguments => new(arguments[0] == failing ? 128 : 0, arguments[0] == "rev-parse" ? commit : string.Empty));

        actual.Should().BeNull();
    }

    [Theory]
    [InlineData("")]
    [InlineData("HEAD")]
    [InlineData("0123456789abcdef0123456789abcdef0123456g")]
    public async Task ReadAsync_Should_KnowNoState_When_GitNamesNoCommit(string output)
    {
        var actual = await read(arguments => new(0, arguments[0] == "rev-parse" ? output : string.Empty));

        actual.Should().BeNull();
    }

    [Fact]
    public async Task ReadAsync_Should_TakeALongCommit()
    {
        var longCommit = new string('a', 64);

        var actual = await read(arguments => new(0, arguments[0] == "rev-parse" ? longCommit : string.Empty));

        actual!.Commit.Should().Be(longCommit);
    }

    [Fact]
    public async Task ReadAsync_Should_LeaveOutTheWarningsOfGit()
    {
        write("src/A.cs", "changed");

        var actual = await read(arguments => arguments[0] switch
        {
            "rev-parse" => new(0, commit),
            "ls-files" => new(0, "warning: could not open directory 'secret/'\n"),
            _ => new(0, "src/A.cs\0warning: in the working copy of 'src/A.cs', LF will be replaced by CRLF\n"),
        });

        actual!.Files.Keys.Should().Equal("src/A.cs");
    }

    [Fact]
    public async Task ReadAsync_Should_KnowNoState_When_AWarningStandsInsideTheList()
    {
        var actual = await read(arguments => new(0, arguments[0] == "rev-parse" ? commit : "warning: something\nsrc/A.cs\0"));

        actual.Should().BeNull();
    }

    [Theory]
    [InlineData(2_000, true)]
    [InlineData(2_001, false)]
    public async Task ReadAsync_Should_KnowNoState_When_TooManyFilesChanged(int count, bool known)
    {
        var list = new StringBuilder();

        for (var number = 0; number < count; number++)
        {
            list.Append("src/").Append(number).Append(".cs\0");
        }

        var actual = await read(arguments => new(0, arguments[0] == "rev-parse" ? commit : list.ToString()));

        (actual is not null).Should().Be(known);
    }

    [Fact]
    public async Task ReadAsync_Should_NotThrow_When_ItIsCancelled()
    {
        var git = new ScriptedCommandRunner(arguments => new(0, arguments[0] == "rev-parse" ? commit : string.Empty));

        var actual = await new WorkspaceStateReader(Root, git).ReadAsync(commit: null, new CancellationToken(canceled: true));

        actual.Should().BeNull();
        git.Commands.Should().BeEmpty();
    }

    [Fact]
    public async Task ReadAsync_Should_GiveUp_When_GitTakesTooLong()
    {
        var git = Substitute.For<MTPR.Agent.Core.Abstractions.ICommandRunner>();
        git.RunAsync(Arg.Any<string>(), Arg.Any<IReadOnlyList<string>>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(async call =>
            {
                await Task.Delay(Timeout.Infinite, call.Arg<CancellationToken>());

                return new CommandResult(0, commit);
            });

        var actual = await new WorkspaceStateReader(Root, git, TimeSpan.FromMilliseconds(50)).ReadAsync(commit: null, TestContext.Current.CancellationToken);

        actual.Should().BeNull();
    }

    [Fact]
    public void PathsOf_Should_NameEveryFileOnce_AsGitDoes()
    {
        var target = new WorkspaceStateReader(Root, commands);

        target.PathsOf(["src/A.cs"]).Should().Equal("src/A.cs");
        target.PathsOf(["./src/other/../A.cs"]).Should().Equal("src/A.cs");
        target.PathsOf([Path.Combine("src", "A.cs")]).Should().Equal("src/A.cs");
        target.PathsOf([PathOf("src/A.cs")]).Should().Equal("src/A.cs");
        target.PathsOf([string.Empty]).Should().Equal(string.Empty);
        target.PathsOf(["src/A.cs", "./src/A.cs", "src/B.cs", string.Empty, "src\\A.cs", string.Empty]).Should().Equal("src/A.cs", "src/B.cs", string.Empty);
    }

    [Fact]
    public void PathsOf_Should_KeepThePathThatNoFileCanHave()
    {
        // The model named it in a call that failed. The conversation goes on after it.
        const string impossible = "src/A\0.cs";

        new WorkspaceStateReader(Root, commands).PathsOf([impossible, "src/A.cs"]).Should().Equal(impossible, "src/A.cs");
    }

    // The time limit of the reader is for the user who waits for it. A machine that is busy with other tests can need longer for Git,
    // and these tests are about what Git names.
    private WorkspaceStateReader readerOf(string workspace) => new(workspace, commands, TimeSpan.FromMinutes(5));

    private Task<WorkspaceState?> read(Func<IReadOnlyList<string>, CommandResult> answer) =>
        new WorkspaceStateReader(Root, new ScriptedCommandRunner(answer)).ReadAsync(commit: null, TestContext.Current.CancellationToken);

    private void write(string path, string content)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(PathOf(path))!);
        File.WriteAllText(PathOf(path), content);
    }

    private async Task createRepositoryAsync()
    {
        await git("init");
        await git("config", "user.email", "test@example.invalid");
        await git("config", "user.name", "Test");
        await git("config", "core.autocrlf", "false");
        write(".gitignore", "bin/\n");
        write("src/Changed.cs", "first");
        write("src/Staged.cs", "first");
        write("src/Deleted.cs", "first");
        write("src/Same.cs", "first");
        await git("add", ".");
        await git("commit", "-m", "the first commit");
    }

    private Task<string> git(params string[] arguments) => run(Root, arguments);

    private async Task<string> run(string directory, params string[] arguments)
    {
        var result = await commands.RunAsync("git", arguments, directory, TestContext.Current.CancellationToken);

        result.ExitCode.Should().Be(0, result.Output);

        return result.Output;
    }
}
