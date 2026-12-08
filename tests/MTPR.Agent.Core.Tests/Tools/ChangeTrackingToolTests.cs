using System.Diagnostics;
using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Exceptions;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Models.Coding;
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
}
