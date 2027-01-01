using System.Diagnostics;
using System.Text.Json;
using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Exceptions;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Models.Coding;
using MTPR.Agent.Core.Models.Repositories;
using MTPR.Agent.Core.Tests.TestDoubles;
using MTPR.Agent.Core.Tools;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Tools;

public sealed class ChangeTrackingToolTests : UnitTest
{
    private readonly CodingSession session = new();

    [Theory]
    [InlineData(0, "0123456789012345678901234567890123456789", "0123456789012345678901234567890123456789")]
    [InlineData(0, "invalid", "")]
    [InlineData(1, "0123456789012345678901234567890123456789", "")]
    public async Task ExecuteAsync_CapturesBaselineBeforeFirstChange(int exitCode, string output, string expected)
    {
        var runner = Substitute.For<ICommandRunner>();
        runner.RunAsync("git", Arg.Any<IReadOnlyList<string>>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new CommandResult(exitCode, output));
        var tool = new ChangeTrackingTool(new StubTool("write_file"), session, Path.GetTempPath(), runner);
        var call = new ToolCall("1", "write_file", JsonTestData.Parse("""{"path":"a.txt"}"""));

        await tool.ExecuteAsync(call, TestContext.Current.CancellationToken);
        await tool.ExecuteAsync(call, TestContext.Current.CancellationToken);
        session.SetReviewBaseCommit("later baseline");

        session.ReviewBaseCommit.Should().Be(expected);
        await runner.Received(1).RunAsync("git", Arg.Any<IReadOnlyList<string>>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ExecuteAsync_WhenBaselineReadFails_RecordsUnavailable()
    {
        var runner = Substitute.For<ICommandRunner>();
        runner.RunAsync(Arg.Any<string>(), Arg.Any<IReadOnlyList<string>>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromException<CommandResult>(new InvalidOperationException()));
        var tool = new ChangeTrackingTool(new StubTool("write_file"), session, Path.GetTempPath(), runner);

        await tool.ExecuteAsync(new ToolCall("1", "write_file", JsonTestData.Parse("""{"path":"a.txt"}""")), TestContext.Current.CancellationToken);

        session.ReviewBaseCommit.Should().BeEmpty();
    }

    [Theory]
    [InlineData("status")]
    [InlineData("diff")]
    [InlineData("log")]
    [InlineData("branch")]
    [InlineData("summary")]
    [InlineData("show")]
    [InlineData("blame")]
    [InlineData("create_branch")]
    public async Task ExecuteAsync_Should_KeepResults_When_GitOperationIsReadOnly(string operation)
    {
        session.RecordBuild(true);
        session.RecordTests(true, 1);
        var tool = new ChangeTrackingTool(new StubTool("git"), session);

        await tool.ExecuteAsync(
            new("call-1", "git", JsonTestData.Parse($$"""{ "operation": "{{operation}}" }""")),
            TestContext.Current.CancellationToken);

        session.Build.Should().Be(VerificationState.Passed);
        session.Tests.Should().Be(VerificationState.Passed);
        session.ChangedPaths.Should().BeEmpty();
    }

    [Fact]
    public async Task ExecuteAsync_Should_RecordUnknown_When_GitOperationCanChangeFiles()
    {
        var tool = new ChangeTrackingTool(new StubTool("git"), session);

        await tool.ExecuteAsync(
            new("call-1", "git", JsonTestData.Parse("""{ "operation": "commit" }""")),
            TestContext.Current.CancellationToken);

        session.ChangedPaths.Should().Equal(string.Empty);
    }

    [Fact]
    public async Task ExecuteAsync_Should_RecordActualChanges_When_CommandChangesWorkspace()
    {
        var root = Path.Combine(Path.GetTempPath(), "mtpr-snapshot-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            File.WriteAllText(Path.Combine(root, "modified.cs"), "before");
            File.WriteAllText(Path.Combine(root, "deleted.cs"), "before");
            File.WriteAllText(Path.Combine(root, "unchanged.cs"), "same");
            Directory.CreateDirectory(Path.Combine(root, "nested"));
            Directory.CreateDirectory(Path.Combine(root, ".git"));
            var inner = Substitute.For<ITool>();
            inner.Definition.Returns(new StubTool("run_command").Definition);
            inner.ExecuteAsync(Arg.Any<ToolCall>(), Arg.Any<CancellationToken>()).Returns(_ =>
            {
                File.WriteAllText(Path.Combine(root, "modified.cs"), "after");
                File.Delete(Path.Combine(root, "deleted.cs"));
                File.WriteAllText(Path.Combine(root, "added.cs"), "new");
                File.WriteAllText(Path.Combine(root, "nested", "added.cs"), "new");
                File.WriteAllText(Path.Combine(root, ".git", "metadata"), "ignored");
                return new ToolResult("call-1", ToolStatus.Succeeded, "done");
            });
            var tool = new ChangeTrackingTool(inner, session, root);

            await tool.ExecuteAsync(new("call-1", "run_command", JsonTestData.Parse("{}")), TestContext.Current.CancellationToken);

            session.ChangedPaths.Should().BeEquivalentTo("modified.cs", "deleted.cs", "added.cs", "nested/added.cs");
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Theory]
    [InlineData(ToolStatus.Succeeded)]
    [InlineData(ToolStatus.Failed)]
    public async Task ExecuteAsync_Should_TellWhatACommandChanged_WithoutTheFilesThatGitIgnores(ToolStatus status)
    {
        var root = createWorkspace();
        try
        {
            write(root, "src/Modified.cs", "src/Deleted.cs", "src/Same.cs");
            var runner = gitRunner((exitCode: 0, output: "obj/out.dll\n"));
            var command = ending("run_command", status, () =>
            {
                File.WriteAllText(Path.Combine(root, "src", "Modified.cs"), "after");
                File.Delete(Path.Combine(root, "src", "Deleted.cs"));
                write(root, "src/Added.cs", "obj/out.dll");
            });
            var tool = new ChangeTrackingTool(command, session, root, runner);

            var actual = await tool.ExecuteAsync(new("call-1", "run_command", JsonTestData.Parse("{}")), TestContext.Current.CancellationToken);

            // A command that failed changed what it changed before. Only the paths are known: nobody kept the files as they were.
            actual.Status.Should().Be(status);
            actual.Content.Should().Be("the outcome");
            actual.Changes.Should().BeEquivalentTo(
            [
                new FileChange("src/Added.cs", FileChangeType.Added, 0, 0, null),
                new FileChange("src/Deleted.cs", FileChangeType.Deleted, 0, 0, null),
                new FileChange("src/Modified.cs", FileChangeType.Modified, 0, 0, null)
            ]);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public async Task ExecuteAsync_Should_KeepTheChangesThatTheToolDescribes()
    {
        var root = createWorkspace();
        try
        {
            FileChange described = new("src/A.cs", FileChangeType.Added, 1, 0, "@@ -0,0 +1,1 @@\n+src/A.cs");
            var moving = new DelegateTool("move_file", (call, _) =>
            {
                write(root, "src/A.cs", "src/B.cs");

                return Task.FromResult(new ToolResult(call.Id, ToolStatus.Succeeded, "the outcome") { Changes = [described] });
            });
            var tool = new ChangeTrackingTool(moving, session, root);

            var actual = await tool.ExecuteAsync(new("call-1", "move_file", JsonTestData.Parse("{}")), TestContext.Current.CancellationToken);

            // The comparison of the workspace records the change for the verification, and knows less about it than the tool.
            actual.Changes.Should().Equal(described);
            session.ChangedPaths.Should().BeEquivalentTo("src/A.cs", "src/B.cs");
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public async Task ExecuteAsync_Should_TellNoChange_When_AToolDescribesOneThatDidNotHappen()
    {
        var root = createWorkspace();
        try
        {
            write(root, "src/A.cs");
            FileChange described = new("src/A.cs", FileChangeType.Modified, 0, 0, string.Empty);
            var formatting = new DelegateTool(
                "sample__format",
                (call, _) => Task.FromResult(new ToolResult(call.Id, ToolStatus.Succeeded, "the outcome") { Changes = [described] }));
            var tool = new ChangeTrackingTool(formatting, session, root, usePathArgument: false);

            var actual = await tool.ExecuteAsync(new("call-1", "sample__format", JsonTestData.Parse("{}")), TestContext.Current.CancellationToken);

            actual.Status.Should().Be(ToolStatus.Succeeded);
            actual.Changes.Should().BeEmpty();
            session.ChangedPaths.Should().BeEmpty();
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public async Task ExecuteAsync_Should_TellNoChange_When_ACommandChangedNothing()
    {
        var root = createWorkspace();
        try
        {
            write(root, "src/A.cs");
            var tool = new ChangeTrackingTool(new StubTool("run_command"), session, root);

            var actual = await tool.ExecuteAsync(new("call-1", "run_command", JsonTestData.Parse("{}")), TestContext.Current.CancellationToken);

            actual.Changes.Should().BeEmpty();
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public async Task ExecuteAsync_Should_InvalidateWithoutUnknownChange_When_CommandChangesNothing()
    {
        var root = Path.Combine(Path.GetTempPath(), "mtpr-snapshot-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            session.RecordBuild(true);
            var tool = new ChangeTrackingTool(new StubTool("run_command"), session, root);

            await tool.ExecuteAsync(new("call-1", "run_command", JsonTestData.Parse("{}")), TestContext.Current.CancellationToken);

            session.Build.Should().Be(VerificationState.NotRun);
            session.ChangedPaths.Should().BeEmpty();
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public async Task ExecuteAsync_Should_LeaveOutTheChangesThatGitIgnores_When_ACommandChangesTheWorkspace()
    {
        var root = createWorkspace();
        try
        {
            List<IReadOnlyList<string>> questions = [];
            var runner = gitRunner((exitCode: 0, output: "obj/Debug/out.dll\nbin/out.dll\n"), questions);
            var tool = new ChangeTrackingTool(writing("run_command", root, "src/A.cs", "obj/Debug/out.dll", "bin/out.dll"), session, root, runner);

            await tool.ExecuteAsync(new("call-1", "run_command", JsonTestData.Parse("{}")), TestContext.Current.CancellationToken);

            session.ChangedPaths.Should().Equal("src/A.cs");
            questions.Should().ContainSingle().Which.Take(4).Should().Equal("-c", "core.quotePath=false", "check-ignore", "--");
            questions[0].Skip(4).Should().BeEquivalentTo("bin/out.dll", "obj/Debug/out.dll", "src/A.cs");
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Theory]
    [InlineData(1, "")]
    [InlineData(128, "fatal: not a git repository")]
    public async Task ExecuteAsync_Should_RecordEveryChange_When_GitIgnoresNoneOrCannotTell(int exitCode, string output)
    {
        var root = createWorkspace();
        try
        {
            var runner = gitRunner((exitCode, output));
            var tool = new ChangeTrackingTool(writing("run_command", root, "src/A.cs", "obj/out.dll"), session, root, runner);

            await tool.ExecuteAsync(new("call-1", "run_command", JsonTestData.Parse("{}")), TestContext.Current.CancellationToken);

            session.ChangedPaths.Should().BeEquivalentTo("src/A.cs", "obj/out.dll");
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public async Task ExecuteAsync_Should_RecordEveryChange_When_GitCannotBeAsked()
    {
        var root = createWorkspace();
        try
        {
            var runner = gitRunner(null);
            var tool = new ChangeTrackingTool(writing("run_command", root, "src/A.cs", "obj/out.dll"), session, root, runner);

            await tool.ExecuteAsync(new("call-1", "run_command", JsonTestData.Parse("{}")), TestContext.Current.CancellationToken);

            session.ChangedPaths.Should().BeEquivalentTo("src/A.cs", "obj/out.dll");
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public async Task ExecuteAsync_Should_AskGitInParts_When_ACommandChangesManyFiles()
    {
        var root = createWorkspace();
        try
        {
            string[] files = [.. Enumerable.Range(0, 200).Select(index => $"generated/{new string('f', 50)}{index:D3}.txt")];
            List<IReadOnlyList<string>> questions = [];
            var runner = gitRunner((exitCode: 1, output: string.Empty), questions);
            var tool = new ChangeTrackingTool(writing("run_command", root, files), session, root, runner);

            await tool.ExecuteAsync(new("call-1", "run_command", JsonTestData.Parse("{}")), TestContext.Current.CancellationToken);

            // Every part names fewer characters than a command line holds, and together they name every change once.
            questions.Should().HaveCountGreaterThan(1);
            questions.Should().OnlyContain(arguments => arguments.Skip(4).Sum(path => path.Length + 1) <= 8_000);
            questions.SelectMany(arguments => arguments.Skip(4)).Should().BeEquivalentTo(files);
            session.ChangedPaths.Should().BeEquivalentTo(files);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public async Task ExecuteAsync_Should_NotAskGit_When_TheCommandChangedNothing()
    {
        var root = createWorkspace();
        try
        {
            var runner = gitRunner((exitCode: 0, output: string.Empty));
            var tool = new ChangeTrackingTool(new StubTool("run_command"), session, root, runner);

            await tool.ExecuteAsync(new("call-1", "run_command", JsonTestData.Parse("{}")), TestContext.Current.CancellationToken);

            session.ChangedPaths.Should().BeEmpty();
            await runner.DidNotReceive().RunAsync(
                "git",
                Arg.Is<IReadOnlyList<string>>(arguments => arguments.Contains("check-ignore")),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>());
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public async Task ExecuteAsync_Should_RecordEveryChange_WithoutAskingGit_When_TheRunIsCancelled()
    {
        var root = createWorkspace();
        try
        {
            using var cancellation = new CancellationTokenSource();
            await cancellation.CancelAsync();
            var runner = gitRunner((exitCode: 0, output: "obj/out.dll\n"));
            var tool = new ChangeTrackingTool(writing("run_command", root, "src/A.cs", "obj/out.dll"), session, root, runner);

            await tool.ExecuteAsync(new("call-1", "run_command", JsonTestData.Parse("{}")), cancellation.Token);

            session.ChangedPaths.Should().BeEquivalentTo("src/A.cs", "obj/out.dll");
            await runner.DidNotReceive().RunAsync(
                "git",
                Arg.Is<IReadOnlyList<string>>(arguments => arguments.Contains("check-ignore")),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>());
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public async Task ExecuteAsync_Should_RecordEveryChange_AndStop_When_TheQuestionToGitIsCancelled()
    {
        var root = createWorkspace();
        try
        {
            using var cancellation = new CancellationTokenSource();
            var runner = Substitute.For<ICommandRunner>();
            runner.RunAsync("git", Arg.Any<IReadOnlyList<string>>(), Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(call =>
            {
                if (!call.ArgAt<IReadOnlyList<string>>(1).Contains("check-ignore"))
                {
                    return Task.FromResult(new CommandResult(0, "0123456789012345678901234567890123456789"));
                }

                cancellation.Cancel();
                return Task.FromException<CommandResult>(new OperationCanceledException(cancellation.Token));
            });
            var tool = new ChangeTrackingTool(writing("run_command", root, "src/A.cs", "obj/out.dll"), session, root, runner);

            var act = () => tool.ExecuteAsync(new("call-1", "run_command", JsonTestData.Parse("{}")), cancellation.Token);

            await act.Should().ThrowAsync<OperationCanceledException>();
            session.ChangedPaths.Should().BeEquivalentTo("src/A.cs", "obj/out.dll");
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public async Task ExecuteAsync_Should_LeaveOutTheIgnoredChanges_When_TheCommandThrows()
    {
        var root = createWorkspace();
        try
        {
            var runner = gitRunner((exitCode: 0, output: "obj/out.dll\n"));
            var inner = Substitute.For<ITool>();
            inner.Definition.Returns(new StubTool("run_command").Definition);
            inner.ExecuteAsync(Arg.Any<ToolCall>(), Arg.Any<CancellationToken>()).Returns<Task<ToolResult>>(_ =>
            {
                write(root, "src/A.cs", "obj/out.dll");
                throw new InvalidOperationException("boom");
            });
            var tool = new ChangeTrackingTool(inner, session, root, runner);

            var act = () => tool.ExecuteAsync(new("call-1", "run_command", JsonTestData.Parse("{}")), TestContext.Current.CancellationToken);

            await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("boom");
            session.ChangedPaths.Should().Equal("src/A.cs");
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public async Task ExecuteAsync_Should_RecordUnknown_When_WorkspaceCannotBeRead()
    {
        var root = Path.Combine(Path.GetTempPath(), "mtpr-missing-" + Guid.NewGuid().ToString("N"));
        var tool = new ChangeTrackingTool(new StubTool("run_command"), session, root);

        await tool.ExecuteAsync(new("call-1", "run_command", JsonTestData.Parse("{}")), TestContext.Current.CancellationToken);

        session.ChangedPaths.Should().Equal(string.Empty);
    }

    [Fact]
    public async Task ExecuteAsync_Should_RecordUnknown_When_CommandRemovesWorkspace()
    {
        var root = Path.Combine(Path.GetTempPath(), "mtpr-snapshot-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        var inner = Substitute.For<ITool>();
        inner.Definition.Returns(new StubTool("run_command").Definition);
        inner.ExecuteAsync(Arg.Any<ToolCall>(), Arg.Any<CancellationToken>()).Returns(_ =>
        {
            Directory.Delete(root);
            return new ToolResult("call-1", ToolStatus.Failed, "failed");
        });
        var tool = new ChangeTrackingTool(inner, session, root);

        await tool.ExecuteAsync(new("call-1", "run_command", JsonTestData.Parse("{}")), TestContext.Current.CancellationToken);

        session.ChangedPaths.Should().Equal(string.Empty);
    }

    [Fact]
    public async Task ExecuteAsync_Should_RecordUnknown_When_WorkspaceContainsSymbolicLink()
    {
        var root = Path.Combine(Path.GetTempPath(), "mtpr-snapshot-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var target = Path.Combine(root, "target");
            Directory.CreateDirectory(target);
            if (OperatingSystem.IsWindows())
            {
                var start = new ProcessStartInfo("cmd.exe") { UseShellExecute = false, CreateNoWindow = true };
                start.ArgumentList.Add("/c");
                start.ArgumentList.Add("mklink");
                start.ArgumentList.Add("/J");
                start.ArgumentList.Add(Path.Combine(root, "link"));
                start.ArgumentList.Add(target);
                using var process = Process.Start(start)!;
                await process.WaitForExitAsync(TestContext.Current.CancellationToken);
                process.ExitCode.Should().Be(0);
            }
            else
            {
                Directory.CreateSymbolicLink(Path.Combine(root, "link"), target);
            }

            var tool = new ChangeTrackingTool(new StubTool("run_command"), session, root);
            await tool.ExecuteAsync(new("call-1", "run_command", JsonTestData.Parse("{}")), TestContext.Current.CancellationToken);

            session.ChangedPaths.Should().Equal(string.Empty);
        }
        finally
        {
            var link = Path.Combine(root, "link");
            if (Directory.Exists(link))
            {
                Directory.Delete(link);
            }
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public async Task ExecuteAsync_Should_InvalidateResults_When_InnerToolSucceeded()
    {
        session.RecordBuild(true);
        session.RecordTests(true, 1);
        var tool = new ChangeTrackingTool(new StubTool("write_file"), session);

        var actual = await tool.ExecuteAsync(
            new("call-1", "write_file", JsonTestData.Parse("{}")),
            TestContext.Current.CancellationToken);

        actual.Status.Should().Be(ToolStatus.Succeeded);
        session.Build.Should().Be(VerificationState.NotRun);
        session.Tests.Should().Be(VerificationState.NotRun);
    }

    [Fact]
    public async Task ExecuteAsync_Should_RecordPath_When_CallHasPath()
    {
        var tool = new ChangeTrackingTool(new StubTool("write_file"), session);

        await tool.ExecuteAsync(
            new("call-1", "write_file", JsonTestData.Parse("""{ "path": "src/A.cs" }""")),
            TestContext.Current.CancellationToken);

        session.ChangedPaths.Should().Equal("src/A.cs");
    }

    [Fact]
    public async Task ExecuteAsync_Should_InvalidateResults_When_InnerToolFailed()
    {
        session.RecordBuild(true);
        var tool = new ChangeTrackingTool(new FailingTool(), session);

        var actual = await tool.ExecuteAsync(
            new("call-1", "read_file", JsonTestData.Parse("{}")),
            TestContext.Current.CancellationToken);

        actual.Status.Should().Be(ToolStatus.Failed);
        session.Build.Should().Be(VerificationState.NotRun);
    }

    [Theory]
    [InlineData("src/A.cs")]
    [InlineData("src/Missing.cs")]
    public async Task ExecuteAsync_Should_RecordNothing_When_AFailedCallLeftItsFileAsItWas(string path)
    {
        var root = createWorkspace();
        try
        {
            // An edit whose text is not in the file changes nothing, and neither does an edit of a file that does not exist.
            write(root, "src/A.cs");
            session.RecordBuild(true);
            var tool = new ChangeTrackingTool(ending("edit_file", ToolStatus.Failed), session, root);

            var actual = await tool.ExecuteAsync(naming("edit_file", path), TestContext.Current.CancellationToken);

            actual.Status.Should().Be(ToolStatus.Failed);
            session.Build.Should().Be(VerificationState.Passed);
            session.ChangedPaths.Should().BeEmpty();
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public async Task ExecuteAsync_Should_RecordNothing_When_ASuccessfulCallLeavesItsFileUnchanged()
    {
        const string content = "public class Order {}";
        var root = createWorkspace();

        try
        {
            var file = Path.Combine(root, "Order.cs");
            File.WriteAllText(file, content);
            session.RecordBuild(true);
            FileChange described = new("Order.cs", FileChangeType.Modified, 0, 0, string.Empty);
            var rewriting = new DelegateTool("write_file", (call, _) =>
            {
                File.WriteAllText(file, content);

                return Task.FromResult(new ToolResult(call.Id, ToolStatus.Succeeded, "the outcome") { Changes = [described] });
            });
            var tool = new ChangeTrackingTool(rewriting, session, root);

            var actual = await tool.ExecuteAsync(naming("write_file", "Order.cs"), TestContext.Current.CancellationToken);

            // The call did what it was asked for, and there is still nothing that has to be built, tested or reviewed again.
            actual.Status.Should().Be(ToolStatus.Succeeded);
            actual.Content.Should().Be("the outcome");
            actual.Changes.Should().BeEmpty();
            session.ChangedPaths.Should().BeEmpty();
            session.Build.Should().Be(VerificationState.Passed);
        }
        finally
        {
            TestDirectory.Delete(root);
        }
    }

    [Fact]
    public async Task ExecuteAsync_Should_KeepTheLastChangeBoundary_When_ASuccessfulEditChangesNothing()
    {
        var root = createWorkspace();

        try
        {
            write(root, "src/Order.cs");
            var file = Path.Combine(root, "src", "Order.cs");
            var tool = new ChangeTrackingTool(ending("edit_file", ToolStatus.Succeeded, () => File.WriteAllText(file, "return 10;")), session, root);
            TestRunRecord failure = new(1, string.Empty, "Name~Refunds", false, 1, ["Shop.OrderTests.Refunds"]);

            await tool.ExecuteAsync(naming("edit_file", "src/Order.cs"), TestContext.Current.CancellationToken);
            session.RecordTestRun(failure, []);
            await tool.ExecuteAsync(naming("edit_file", "src/Order.cs"), TestContext.Current.CancellationToken);

            // The second call writes what the first one wrote, so the test failed with the code as it is now.
            session.HasChangedSince(failure).Should().BeFalse();
            session.ChangedPaths.Should().Equal("src/Order.cs");
        }
        finally
        {
            TestDirectory.Delete(root);
        }
    }

    [Fact]
    public async Task ExecuteAsync_Should_RecordTheChange_When_AFileChangesButItsLengthDoesNot()
    {
        var root = createWorkspace();

        try
        {
            var file = Path.Combine(root, "Order.cs");
            File.WriteAllText(file, "return 10;");
            var time = File.GetLastWriteTimeUtc(file);
            session.RecordBuild(true);
            var tool = new ChangeTrackingTool(
                ending("edit_file", ToolStatus.Succeeded, () =>
                {
                    File.WriteAllText(file, "return 20;");
                    File.SetLastWriteTimeUtc(file, time);
                }),
                session,
                root);

            await tool.ExecuteAsync(naming("edit_file", "Order.cs"), TestContext.Current.CancellationToken);

            // Neither its length nor its time tells that the file says something else now.
            session.ChangedPaths.Should().Equal("Order.cs");
            session.Build.Should().Be(VerificationState.NotRun);
        }
        finally
        {
            TestDirectory.Delete(root);
        }
    }

    [Theory]
    [InlineData("one\ntwo\n", "one\r\ntwo\r\n")]
    [InlineData("one", "\uFEFFone")]
    public async Task ExecuteAsync_Should_RecordTheChange_When_OnlyTheFormOfTheTextChanges(string before, string after)
    {
        var root = createWorkspace();

        try
        {
            var file = Path.Combine(root, "Order.cs");
            File.WriteAllText(file, before);
            var tool = new ChangeTrackingTool(ending("write_file", ToolStatus.Succeeded, () => File.WriteAllText(file, after)), session, root);

            await tool.ExecuteAsync(naming("write_file", "Order.cs"), TestContext.Current.CancellationToken);

            // Other line endings and a byte order mark are other bytes, and Git shows them as a change as well.
            session.ChangedPaths.Should().Equal("Order.cs");
        }
        finally
        {
            TestDirectory.Delete(root);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ExecuteAsync_Should_TellByTheWholeContent_WhetherALargeFileChanged(bool changes)
    {
        var root = createWorkspace();

        try
        {
            var file = Path.Combine(root, "data.json");
            var before = new byte[(4 * 1024 * 1024) + 1];
            byte[] after = [.. before];
            after[^1] = changes ? (byte)1 : (byte)0;
            File.WriteAllBytes(file, before);
            var time = File.GetLastWriteTimeUtc(file);
            var tool = new ChangeTrackingTool(
                ending("write_file", ToolStatus.Succeeded, () =>
                {
                    File.WriteAllBytes(file, after);

                    // The time says the opposite of what happened to the content.
                    File.SetLastWriteTimeUtc(file, changes ? time : time.AddMinutes(1));
                }),
                session,
                root);

            await tool.ExecuteAsync(naming("write_file", "data.json"), TestContext.Current.CancellationToken);

            session.ChangedPaths.Should().HaveCount(changes ? 1 : 0);
        }
        finally
        {
            TestDirectory.Delete(root);
        }
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task ExecuteAsync_Should_RecordTheChange_When_TheContentCannotBeRead(bool before, bool after)
    {
        var root = createWorkspace();
        FileStream? held = null;

        try
        {
            write(root, "src/A.cs");
            session.RecordBuild(true);
            held = before ? hold(root, "src/A.cs") : null;
            var tool = new ChangeTrackingTool(
                ending("write_file", ToolStatus.Succeeded, () =>
                {
                    held?.Dispose();
                    held = after ? hold(root, "src/A.cs") : null;
                }),
                session,
                root);

            await tool.ExecuteAsync(naming("write_file", "src/A.cs"), TestContext.Current.CancellationToken);

            // Nobody can say that the content stayed the same, also when it is not known before and after the call.
            session.ChangedPaths.Should().Equal("src/A.cs");
            session.Build.Should().Be(VerificationState.NotRun);
        }
        finally
        {
            held?.Dispose();
            TestDirectory.Delete(root);
        }
    }

    [Fact]
    public async Task ExecuteAsync_Should_RecordTheChange_When_AFailedCallChangedItsFile()
    {
        var root = createWorkspace();
        try
        {
            write(root, "src/A.cs");
            session.RecordBuild(true);
            var tool = new ChangeTrackingTool(
                ending("edit_file", ToolStatus.Failed, () => File.WriteAllText(Path.Combine(root, "src", "A.cs"), "half of the change")),
                session,
                root);

            await tool.ExecuteAsync(naming("edit_file", "src/A.cs"), TestContext.Current.CancellationToken);

            session.Build.Should().Be(VerificationState.NotRun);
            session.ChangedPaths.Should().Equal("src/A.cs");
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public async Task ExecuteAsync_Should_RecordTheChange_When_ItIsNotKnownWhatAFailedCallLeft()
    {
        var root = createWorkspace();
        try
        {
            write(root, "src/A.cs");
            session.RecordBuild(true);
            var tool = new ChangeTrackingTool(ending("write_file", ToolStatus.Failed), session, root);

            await tool.ExecuteAsync(naming("write_file", "../outside.cs"), TestContext.Current.CancellationToken);

            // A path outside the workspace is not read.
            session.Build.Should().Be(VerificationState.NotRun);
            session.ChangedPaths.Should().Equal("../outside.cs");
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ExecuteAsync_Should_CompareTheWorkspace_When_ACallNamesADirectory(bool changes)
    {
        var root = createWorkspace();
        try
        {
            write(root, "src/A.cs", "src/B.cs");
            session.RecordBuild(true);
            var deleting = new DelegateTool("delete_file", (call, _) =>
            {
                if (changes)
                {
                    File.Delete(Path.Combine(root, "src", "B.cs"));
                }

                return Task.FromResult(new ToolResult(call.Id, ToolStatus.Failed, "'src' is a directory."));
            });
            var tool = new ChangeTrackingTool(deleting, session, root);

            await tool.ExecuteAsync(naming("delete_file", "src"), TestContext.Current.CancellationToken);

            // The directory itself is no file that changed, and a call that left everything in it as it was keeps the results.
            session.ChangedPaths.Should().Equal(changes ? ["src/B.cs"] : []);
            session.Build.Should().Be(changes ? VerificationState.NotRun : VerificationState.Passed);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ExecuteAsync_Should_InvalidateResultsOnlyWhenAFileChanged_When_TheToolChangesNothingElse(bool changes)
    {
        var root = createWorkspace();
        try
        {
            write(root, "src/A.cs");
            session.RecordBuild(true);
            var moving = new DelegateTool("move_file", (call, _) =>
            {
                if (changes)
                {
                    File.Move(Path.Combine(root, "src", "A.cs"), Path.Combine(root, "src", "B.cs"));
                }

                return Task.FromResult(new ToolResult(call.Id, changes ? ToolStatus.Succeeded : ToolStatus.Failed, "the outcome"));
            });
            var tool = new ChangeTrackingTool(moving, session, root, changesOnlyFiles: true);

            await tool.ExecuteAsync(new("call-1", "move_file", JsonTestData.Parse("{}")), TestContext.Current.CancellationToken);

            // The call names no file by a path. All the same it can have changed nothing when every file is as it was, unlike a command.
            session.ChangedPaths.Should().BeEquivalentTo(changes ? ["src/A.cs", "src/B.cs"] : Array.Empty<string>());
            session.Build.Should().Be(changes ? VerificationState.NotRun : VerificationState.Passed);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ExecuteAsync_Should_RecordOnlyWhatChanged_When_ACallThatNamesAFileThrows(bool changes)
    {
        var root = createWorkspace();
        try
        {
            write(root, "src/A.cs");
            session.RecordBuild(true);
            var inner = new WorkspaceChangingStubTool("write_file", () =>
            {
                if (changes)
                {
                    File.WriteAllText(Path.Combine(root, "src", "A.cs"), "half of the change");
                }

                throw new IOException("The disk is full.");
            });
            var tool = new ChangeTrackingTool(inner, session, root);

            var act = () => tool.ExecuteAsync(naming("write_file", "src/A.cs"), TestContext.Current.CancellationToken);

            await act.Should().ThrowAsync<IOException>();
            session.Build.Should().Be(changes ? VerificationState.NotRun : VerificationState.Passed);
            session.ChangedPaths.Should().HaveCount(changes ? 1 : 0);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public async Task ExecuteAsync_Should_KeepResults_When_InnerToolWasDenied()
    {
        session.RecordBuild(true);
        var inner = Substitute.For<ITool>();
        inner.Definition.Returns(new StubTool("write_file").Definition);
        inner.ExecuteAsync(Arg.Any<ToolCall>(), Arg.Any<CancellationToken>())
            .Returns(new ToolResult("call-1", ToolStatus.Denied, "denied"));
        var tool = new ChangeTrackingTool(inner, session);

        await tool.ExecuteAsync(
            new("call-1", "write_file", JsonTestData.Parse("{}")),
            TestContext.Current.CancellationToken);

        session.Build.Should().Be(VerificationState.Passed);
    }

    [Fact]
    public async Task ExecuteAsync_Should_KeepResults_When_ReadOnlyGitThrows()
    {
        session.RecordBuild(true);
        var inner = Substitute.For<ITool>();
        inner.Definition.Returns(new StubTool("git").Definition);
        inner.ExecuteAsync(Arg.Any<ToolCall>(), Arg.Any<CancellationToken>())
            .Returns<Task<ToolResult>>(_ => throw new InvalidOperationException("boom"));
        var tool = new ChangeTrackingTool(inner, session);

        var act = () => tool.ExecuteAsync(
            new("call-1", "git", JsonTestData.Parse("""{ "operation": "status" }""")),
            TestContext.Current.CancellationToken);

        await act.Should().ThrowAsync<InvalidOperationException>();
        session.Build.Should().Be(VerificationState.Passed);
        session.ChangedPaths.Should().BeEmpty();
    }

    [Fact]
    public void Definition_Should_BeTheInnerDefinition()
    {
        var inner = new StubTool("write_file");
        var tool = new ChangeTrackingTool(inner, session);

        tool.Definition.Should().BeSameAs(inner.Definition);
    }

    [Fact]
    public async Task ExecuteAsync_Should_InvalidateResultsAndRethrow_When_InnerToolThrew()
    {
        session.RecordBuild(true);
        var tool = new ChangeTrackingTool(new ThrowingTool(new InvalidOperationException("boom")), session);

        var act = () => tool.ExecuteAsync(
            new("call-1", "write_file", JsonTestData.Parse("{}")),
            TestContext.Current.CancellationToken);

        await act.Should().ThrowAsync<InvalidOperationException>();
        session.Build.Should().Be(VerificationState.NotRun);
    }

    [Fact]
    public async Task ExecuteAsync_Should_KeepResults_When_PolicyViolationWasThrown()
    {
        session.RecordBuild(true);
        var tool = new ChangeTrackingTool(new ThrowingTool(new PolicyViolationException("no")), session);

        var act = () => tool.ExecuteAsync(
            new("call-1", "write_file", JsonTestData.Parse("{}")),
            TestContext.Current.CancellationToken);

        await act.Should().ThrowAsync<PolicyViolationException>();
        session.Build.Should().Be(VerificationState.Passed);
    }

    [Fact]
    public async Task ExecuteAsync_Should_FindChangesInWorkspace_When_PathArgumentIsNotUsed()
    {
        var root = Path.Combine(Path.GetTempPath(), "mtpr-snapshot-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            File.WriteAllText(Path.Combine(root, "template.txt"), "template");
            var inner = new WorkspaceChangingStubTool(
                "sample__generate",
                () => File.WriteAllText(Path.Combine(root, "Generated.cs"), "public sealed class Generated;"));
            var tool = new ChangeTrackingTool(inner, session, root, usePathArgument: false);

            await tool.ExecuteAsync(
                new("call-1", "sample__generate", JsonTestData.Parse("""{ "path": "template.txt" }""")),
                TestContext.Current.CancellationToken);

            // The path argument names the input of the tool. The change is the file that the tool wrote.
            session.ChangedPaths.Should().Equal("Generated.cs");
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public async Task ExecuteAsync_Should_AcceptAnyPathArgument_When_PathArgumentIsNotUsed()
    {
        session.RecordBuild(true);
        var tool = new ChangeTrackingTool(new StubTool("sample__generate"), session, usePathArgument: false);

        var actual = await tool.ExecuteAsync(
            new("call-1", "sample__generate", JsonTestData.Parse("""{ "path": ["a.txt", "b.txt"] }""")),
            TestContext.Current.CancellationToken);

        actual.Status.Should().Be(ToolStatus.Succeeded);
        session.Build.Should().Be(VerificationState.NotRun);
        session.ChangedPaths.Should().Equal(string.Empty);
    }

    [Theory]
    [InlineData("src/App.cs")]
    [InlineData("./src/App.cs")]
    [InlineData("src//App.cs")]
    [InlineData("src/other/../App.cs")]
    public async Task ExecuteAsync_Should_RecordTheFileByOnePath_HoweverTheCallWritesIt(string path)
    {
        var root = createWorkspace();

        try
        {
            write(root, "src/App.cs");
            var file = Path.Combine(root, "src", "App.cs");
            var tool = new ChangeTrackingTool(ending("edit_file", ToolStatus.Succeeded, () => File.WriteAllText(file, "after")), session, root);

            await tool.ExecuteAsync(naming("edit_file", path), TestContext.Current.CancellationToken);

            session.ChangedPaths.Should().Equal("src/App.cs");
        }
        finally
        {
            TestDirectory.Delete(root);
        }
    }

    [Fact]
    public async Task ExecuteAsync_Should_RecordADeletedFile_AsTheFileSystemKeptItsName()
    {
        const string otherCase = "SRC/app.cs";
        var root = createWorkspace();

        try
        {
            write(root, "src/App.cs");
            var isFound = File.Exists(Path.Combine(root, otherCase));
            var tool = new ChangeTrackingTool(
                ending("delete_file", ToolStatus.Succeeded, () => Directory.Delete(Path.Combine(root, "src"), recursive: true)),
                session,
                root);

            await tool.ExecuteAsync(naming("delete_file", otherCase), TestContext.Current.CancellationToken);

            // After the call nothing says any more how the name of the file was kept, so the file system is asked before it.
            // Where the case of letters counts, the call names a file that was never there.
            session.ChangedPaths.Should().Equal(isFound ? ["src/App.cs"] : []);
        }
        finally
        {
            TestDirectory.Delete(root);
        }
    }

    [Fact]
    public async Task ExecuteAsync_Should_RecordAPathThatNoFileCanHave_AsTheCallWritesIt()
    {
        const string impossible = "./src/\0.cs";
        var root = createWorkspace();

        try
        {
            var tool = new ChangeTrackingTool(ending("write_file", ToolStatus.Failed), session, root);

            await tool.ExecuteAsync(
                new("call-1", "write_file", JsonSerializer.SerializeToElement(new { path = impossible })),
                TestContext.Current.CancellationToken);

            session.ChangedPaths.Should().Equal(impossible);
        }
        finally
        {
            TestDirectory.Delete(root);
        }
    }

    private static string createWorkspace()
    {
        var root = Path.Combine(Path.GetTempPath(), "mtpr-snapshot-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);

        return root;
    }

    private static void write(string root, params string[] paths)
    {
        foreach (var path in paths)
        {
            var file = Path.Combine(root, path);
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllText(file, path);
        }
    }

    private static WorkspaceChangingStubTool writing(string name, string root, params string[] paths) => new(name, () => write(root, paths));

    // Nobody else can read the file as long as the stream is open.
    private static FileStream hold(string root, string path) => new(Path.Combine(root, path), FileMode.Open, FileAccess.ReadWrite, FileShare.None);

    private static DelegateTool ending(string name, ToolStatus status, Action? change = null) => new(name, (call, _) =>
    {
        change?.Invoke();

        return Task.FromResult(new ToolResult(call.Id, status, "the outcome"));
    });

    private static ToolCall naming(string name, string path) => new("call-1", name, JsonTestData.Parse($$"""{ "path": "{{path}}" }"""));

    // Answers the baseline of the task, and every question which paths Git ignores with the given answer, or with a failure.
    private static ICommandRunner gitRunner((int exitCode, string output)? ignoreAnswer, List<IReadOnlyList<string>>? questions = null)
    {
        var runner = Substitute.For<ICommandRunner>();
        runner.RunAsync("git", Arg.Any<IReadOnlyList<string>>(), Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(call =>
        {
            var arguments = call.ArgAt<IReadOnlyList<string>>(1);

            if (!arguments.Contains("check-ignore"))
            {
                return Task.FromResult(new CommandResult(0, "0123456789012345678901234567890123456789"));
            }

            questions?.Add([.. arguments]);

            return ignoreAnswer is { } answer
                ? Task.FromResult(new CommandResult(answer.exitCode, answer.output))
                : Task.FromException<CommandResult>(new InvalidOperationException("git is missing"));
        });

        return runner;
    }
}
