using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Models.Coding;
using MTPR.Agent.Core.Reviewers;
using MTPR.Agent.Core.Runners;
using MTPR.Agent.Core.Tests.Tools;

namespace MTPR.Agent.Core.Tests.Reviewers;

public sealed class ReviewChangeInputCollectorTests : WorkspaceTestBase, IDisposable
{
    public new void Dispose()
    {
        var gitDirectory = PathOf(".git");
        if (Directory.Exists(gitDirectory))
        {
            foreach (var path in Directory.EnumerateFiles(gitDirectory, "*", SearchOption.AllDirectories))
            {
                File.SetAttributes(path, FileAttributes.Normal);
            }
        }

        base.Dispose();
    }

    [Fact]
    public async Task CollectAsync_CapturesStagedUnstagedAndUntrackedContent()
    {
        var runner = new ProcessCommandRunner();
        await git(runner, "init");
        await git(runner, "config", "user.email", "review@example.invalid");
        await git(runner, "config", "user.name", "Review Test");
        await File.WriteAllTextAsync(PathOf("tracked.txt"), "original\n", TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(PathOf("rename.txt"), "rename content\n", TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(PathOf("deleted.txt"), "delete content\n", TestContext.Current.CancellationToken);
        await git(runner, "add", ".");
        await git(runner, "commit", "-m", "initial");
        var baseline = await runner.RunAsync("git", ["rev-parse", "HEAD"], Root, TestContext.Current.CancellationToken);
        var session = new CodingSession();
        session.SetReviewBaseCommit(baseline.Output.Trim());
        await File.WriteAllTextAsync(PathOf("committed.txt"), "committed content\n", TestContext.Current.CancellationToken);
        await git(runner, "add", "committed.txt");
        await git(runner, "commit", "-m", "task change");
        await File.WriteAllTextAsync(PathOf("tracked.txt"), "staged\n", TestContext.Current.CancellationToken);
        await git(runner, "add", "tracked.txt");
        await git(runner, "mv", "rename.txt", "renamed.txt");
        File.Delete(PathOf("deleted.txt"));
        await File.WriteAllTextAsync(PathOf("tracked.txt"), "working\n", TestContext.Current.CancellationToken);
        await File.WriteAllBytesAsync(PathOf("new file.bin"), [0, 1, 255], TestContext.Current.CancellationToken);

        var input = await new ReviewChangeInputCollector(runner, session).CollectAsync(Root, TestContext.Current.CancellationToken);

        input.CommittedDiff.Should().Contain("+committed content");
        input.StagedDiff.Should().Contain("+staged").And.Contain("-original");
        input.StagedDiff.Should().Contain("rename from rename.txt").And.Contain("rename to renamed.txt");
        input.WorkingTreeDiff.Should().Contain("+working").And.Contain("-staged");
        input.WorkingTreeDiff.Should().Contain("deleted file mode").And.Contain("-delete content");
        input.UntrackedFiles.Should().ContainSingle().Which.Path.Should().Be("new file.bin");
        Convert.FromBase64String(input.UntrackedFiles[0].Base64Content).Should().Equal(0, 1, 255);
    }

    [Fact]
    public async Task CollectAsync_Should_ReadTheChanges_When_AFileHasItsCommittedContentAgain()
    {
        var runner = new ProcessCommandRunner();
        await commitWithConvertedLineEndingsAsync(runner, "source.cs", "class Source;\n");

        // Git takes a file for changed by its time, until it has compared the content.
        File.SetLastWriteTimeUtc(PathOf("source.cs"), DateTime.UtcNow.AddMinutes(-5));

        var input = await new ReviewChangeInputCollector(runner).CollectAsync(Root, TestContext.Current.CancellationToken);

        input.WorkingTreeDiff.Should().BeEmpty();
    }

    [Fact]
    public async Task CollectAsync_Should_HoldNoWarningOfGit_When_GitConvertsTheLineEndings()
    {
        var runner = new ProcessCommandRunner();
        await commitWithConvertedLineEndingsAsync(runner, "source.cs", "class Source;\n");
        await File.WriteAllTextAsync(PathOf("source.cs"), "class Changed;\n", TestContext.Current.CancellationToken);

        var input = await new ReviewChangeInputCollector(runner).CollectAsync(Root, TestContext.Current.CancellationToken);

        input.WorkingTreeDiff.Should().EndWith("-class Source;\n+class Changed;\n");
    }

    [Fact]
    public async Task CollectAsync_RejectsUnavailableTaskBaseline()
    {
        var session = new CodingSession();
        session.RecordChange("source.cs");
        var collector = new ReviewChangeInputCollector(Substitute.For<ICommandRunner>(), session);

        var action = () => collector.CollectAsync(Root, TestContext.Current.CancellationToken);

        await action.Should().ThrowAsync<InvalidOperationException>().WithMessage("*baseline is unavailable*");
    }

    [Theory]
    [InlineData("", 1, "*path is unknown*")]
    [InlineData("ignored.txt", 0, "*ignored by Git*")]
    [InlineData("source.cs", 2, "*ignore check failed*")]
    public async Task CollectAsync_RejectsChangesMissingFromGitInput(string path, int exitCode, string message)
    {
        var session = new CodingSession();
        session.SetReviewBaseCommit(new string('a', 40));
        session.RecordChange(path);
        var collector = new ReviewChangeInputCollector(runnerFor([new(exitCode, "error")]), session);

        var action = () => collector.CollectAsync(Root, TestContext.Current.CancellationToken);

        await action.Should().ThrowAsync<InvalidOperationException>().WithMessage(message);
    }

    [Fact]
    public async Task CollectAsync_AcceptsKnownNonIgnoredChanges()
    {
        var session = new CodingSession();
        session.SetReviewBaseCommit(new string('a', 40));
        session.RecordChange("source.cs");
        var capture = new CommandResult[] { new(1, ""), new(0, ""), new(0, ""), new(0, ""), new(0, "") };
        var collector = new ReviewChangeInputCollector(runnerFor([.. capture, .. capture]), session);

        var result = await collector.CollectAsync(Root, TestContext.Current.CancellationToken);

        result.UntrackedFiles.Should().BeEmpty();
    }

    [Fact]
    public async Task CollectAsync_RejectsCommitsChangedDuringCollection()
    {
        var session = new CodingSession();
        session.SetReviewBaseCommit(new string('a', 40));
        var runner = runnerFor([new(0, "first"), new(0, ""), new(0, ""), new(0, ""),
            new(0, "second"), new(0, ""), new(0, ""), new(0, "")]);
        var collector = new ReviewChangeInputCollector(runner, session);

        var action = () => collector.CollectAsync(Root, TestContext.Current.CancellationToken);

        await action.Should().ThrowAsync<InvalidOperationException>().WithMessage("*modified while*");
    }

    [Theory]
    [InlineData("staged")]
    [InlineData("working")]
    [InlineData("untracked")]
    public async Task CollectAsync_RejectsChangesDuringCollection(string changedPart)
    {
        await File.WriteAllTextAsync(PathOf("new.txt"), "content", TestContext.Current.CancellationToken);
        var staged = changedPart == "staged" ? "changed" : "";
        var working = changedPart == "working" ? "changed" : "";
        var untracked = changedPart == "untracked" ? "new.txt\0" : "";
        var runner = runnerFor([new(0, staged), new(0, working), new(0, untracked), new(0, ""), new(0, ""), new(0, "")]);

        var action = () => new ReviewChangeInputCollector(runner).CollectAsync(Root, TestContext.Current.CancellationToken);

        await action.Should().ThrowAsync<InvalidOperationException>().WithMessage("*modified while*");
    }

    [Fact]
    public async Task CollectAsync_RejectsFailedGitAndMalformedFileList()
    {
        var failed = new ReviewChangeInputCollector(runnerFor([new(1, "git error")]));
        var malformed = new ReviewChangeInputCollector(runnerFor([new(0, ""), new(0, ""), new(0, "invalid")]));

        var failedAction = () => failed.CollectAsync(Root, TestContext.Current.CancellationToken);
        var malformedAction = () => malformed.CollectAsync(Root, TestContext.Current.CancellationToken);
        await failedAction.Should().ThrowAsync<InvalidOperationException>().WithMessage("*git error*");
        await malformedAction.Should().ThrowAsync<InvalidOperationException>().WithMessage("*invalid untracked*");
    }

    [Fact]
    public async Task CollectAsync_RejectsOversizedUntrackedFiles()
    {
        using (var stream = File.Create(PathOf("large.bin")))
        {
            stream.SetLength(4 * 1024 * 1024 + 1);
        }
        var runner = runnerFor([new(0, ""), new(0, ""), new(0, "large.bin\0")]);

        var action = () => new ReviewChangeInputCollector(runner).CollectAsync(Root, TestContext.Current.CancellationToken);

        await action.Should().ThrowAsync<InvalidOperationException>().WithMessage("*size limit*");
    }

    [Fact]
    public async Task CollectAsync_RejectsUntrackedFilesThroughLinks()
    {
        var target = PathOf("target");
        var link = PathOf("link");
        Directory.CreateDirectory(target);
        await File.WriteAllTextAsync(Path.Combine(target, "file.txt"), "content", TestContext.Current.CancellationToken);
        if (OperatingSystem.IsWindows())
        {
            var result = await new ProcessCommandRunner().RunAsync("cmd.exe", ["/c", "mklink", "/J", link, target], Root, TestContext.Current.CancellationToken);
            result.ExitCode.Should().Be(0, result.Output);
        }
        else
        {
            Directory.CreateSymbolicLink(link, target);
        }

        try
        {
            var runner = runnerFor([new(0, ""), new(0, ""), new(0, "link/file.txt\0")]);
            var action = () => new ReviewChangeInputCollector(runner).CollectAsync(Root, TestContext.Current.CancellationToken);
            await action.Should().ThrowAsync<InvalidOperationException>().WithMessage("*symbolic links*");
        }
        finally
        {
            Directory.Delete(link);
        }
    }

    // The repository converts line endings, as Git for Windows does unless somebody turns it off.
    private async Task commitWithConvertedLineEndingsAsync(ProcessCommandRunner runner, string path, string content)
    {
        await git(runner, "init");
        await git(runner, "config", "user.email", "review@example.invalid");
        await git(runner, "config", "user.name", "Review Test");
        await git(runner, "config", "core.autocrlf", "true");
        await File.WriteAllTextAsync(PathOf(path), content, TestContext.Current.CancellationToken);
        await git(runner, "add", ".");
        await git(runner, "commit", "-m", "initial");
    }

    private async Task git(ProcessCommandRunner runner, params string[] args)
    {
        var result = await runner.RunAsync("git", args, Root, TestContext.Current.CancellationToken);
        result.ExitCode.Should().Be(0, result.Output);
    }

    private static ICommandRunner runnerFor(CommandResult[] results)
    {
        var runner = Substitute.For<ICommandRunner>();
        var queue = new Queue<CommandResult>(results);
        runner.RunAsync(Arg.Any<string>(), Arg.Any<IReadOnlyList<string>>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromResult(queue.Dequeue()));
        return runner;
    }
}
