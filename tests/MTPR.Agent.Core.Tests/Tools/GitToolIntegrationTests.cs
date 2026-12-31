using System.Diagnostics;
using MTPR.Agent.Core.Abstractions;
using MTPR.Agent.Core.Executors;
using MTPR.Agent.Core.Factories;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Core.Policies;
using MTPR.Agent.Core.Tests.TestDoubles;
using MTPR.Agent.Core.Tools;
using MTPR.Agent.Core.Validators;

namespace MTPR.Agent.Core.Tests.Tools;

/// <summary>
/// Integration tests for GitTool using real git commands in a temporary repository.
/// </summary>
public sealed class GitToolIntegrationTests : WorkspaceTestBase
{
    [Fact]
    public async Task GenerateCommitMessage_Should_WorkThroughRegistryWithRealGit()
    {
        using var tempRepo = new TempGitRepository();
        tempRepo.WriteFile("README.md", "content");
        await tempRepo.RunGitAsync("add", "README.md");
        var registry = AgentToolRegistryFactory.Create(tempRepo.Root, new ProcessCommandRunner(), new CommandAllowListPolicy(["git"]), new StubApprovalService(true));
        var executor = new ToolExecutor(registry, new JsonSchemaValidator());

        var result = await executor.ExecuteAsync(CreateCall("generate_commit_message", "{}"), TestContext.Current.CancellationToken);

        result.Status.Should().Be(ToolStatus.Succeeded);
        result.Content.Should().Be("docs(readme): add README");
        CommitMessageValidator.IsValid(result.Content).Should().BeTrue();
    }

    [Fact]
    public async Task Commit_Should_IncludeStagedChanges_When_AllFlagIsFalse()
    {
        using var tempRepo = new TempGitRepository();
        var runner = new ProcessCommandRunner();
        var approval = new StubApprovalService(true);
        var tool = new GitTool(new  WorkspacePathPolicy(tempRepo.Root), runner, approval, tempRepo.Root);

        tempRepo.WriteFile("file1.txt", "content1");
        tempRepo.WriteFile("file2.txt", "content2");
        await tempRepo.RunGitAsync("add", "file1.txt");

        var call = CreateCall(
            "git",
            """
            {
              "operation": "commit",
              "message": "test(repo): add file1",
              "all": false
            }
            """);

        var result = await tool.ExecuteAsync(call, TestContext.Current.CancellationToken);

        result.Status.Should().Be(ToolStatus.Succeeded);
        var log = await tempRepo.RunGitAsync("log", "--oneline");
        log.Should().Contain("test(repo): add file1");

        var stagedStatus = await tempRepo.RunGitAsync("status", "--short");
        stagedStatus.Should().Contain("file2.txt");
    }

    [Fact]
    public async Task Commit_Should_IncludeAllTrackedChanges_When_AllFlagIsTrue()
    {
        using var tempRepo = new TempGitRepository();
        var runner = new ProcessCommandRunner();
        var approval = new StubApprovalService(true);
        var tool = new GitTool(new WorkspacePathPolicy(tempRepo.Root), runner, approval, tempRepo.Root);

        tempRepo.WriteFile("file1.txt", "initial");
        await tempRepo.RunGitAsync("add", "file1.txt");
        await tempRepo.RunGitAsync("commit", "-m", "test(repo): initial");

        tempRepo.WriteFile("file1.txt", "modified");
        tempRepo.WriteFile("file2.txt", "untracked");

        var call = CreateCall(
            "git",
            """
            {
              "operation": "commit",
              "message": "test(repo): update tracked",
              "all": true
            }
            """);

        var result = await tool.ExecuteAsync(call, TestContext.Current.CancellationToken);

        result.Status.Should().Be(ToolStatus.Succeeded);
        var log = await tempRepo.RunGitAsync("log", "--oneline");
        log.Should().Contain("test(repo): update tracked");

        var status = await tempRepo.RunGitAsync("status", "--short");
        status.Should().Contain("file2.txt");
        status.Should().NotContain("file1.txt");
    }

    [Fact]
    public async Task Summary_Should_ShowStagedAndUnstagedChanges()
    {
        using var tempRepo = new TempGitRepository();
        var runner = new ProcessCommandRunner();
        var tool = new GitTool(
            new WorkspacePathPolicy(tempRepo.Root),
            runner,
            new StubApprovalService(true),
            tempRepo.Root);

        tempRepo.WriteFile("tracked.txt", "initial");
        await tempRepo.RunGitAsync("add", "tracked.txt");
        await tempRepo.RunGitAsync("commit", "-m", "test(repo): initial");
        tempRepo.WriteFile("tracked.txt", "modified");
        tempRepo.WriteFile("file1.txt", "content");
        await tempRepo.RunGitAsync("add", "file1.txt");

        tempRepo.WriteFile("file2.txt", "content");

        var call = CreateCall("git", """{ "operation": "summary" }""");
        var result = await tool.ExecuteAsync(call, TestContext.Current.CancellationToken);

        result.Status.Should().Be(ToolStatus.Succeeded);
        result.Content.Should().Contain("file1.txt");
        result.Content.Should().Contain("file2.txt");
        result.Content.Should().Contain("tracked.txt");
    }

    [Fact]
    public async Task Commit_Should_ShowFileCountInApprovalMessage()
    {
        using var tempRepo = new TempGitRepository();
        var runner = new ProcessCommandRunner();
        var approval = new SpyApprovalService();
        var tool = new GitTool(new WorkspacePathPolicy(tempRepo.Root), runner, approval, tempRepo.Root);

        tempRepo.WriteFile("file1.txt", "content1");
        tempRepo.WriteFile("file2.txt", "content2");
        await tempRepo.RunGitAsync("add", ".");

        var call = CreateCall(
            "git",
            """
            {
              "operation": "commit",
              "message": "test(repo): add files",
              "all": false
            }
            """);

        await tool.ExecuteAsync(call, TestContext.Current.CancellationToken);

        approval.LastMessage.Should().Contain("2 file(s)");
        approval.LastMessage.Should().Contain("staged only");
        approval.LastMessage.Should().Contain("file1.txt").And.Contain("file2.txt");
        approval.LastMessage.Should().Contain("test(repo): add files");
    }

    [Fact]
    public async Task Commit_Should_ShowStagedAndUnstagedCountInApprovalMessage_When_AllIsTrue()
    {
        using var tempRepo = new TempGitRepository();
        var runner = new ProcessCommandRunner();
        var approval = new SpyApprovalService();
        var tool = new GitTool(new WorkspacePathPolicy(tempRepo.Root), runner, approval, tempRepo.Root);

        tempRepo.WriteFile("file1.txt", "initial");
        await tempRepo.RunGitAsync("add", "file1.txt");
        await tempRepo.RunGitAsync("commit", "-m", "test(repo): initial");

        tempRepo.WriteFile("file1.txt", "modified");
        tempRepo.WriteFile("file2.txt", "content2");
        await tempRepo.RunGitAsync("add", "file2.txt");

        var call = CreateCall(
            "git",
            """
            {
              "operation": "commit",
              "message": "test(repo): update",
              "all": true
            }
            """);

        await tool.ExecuteAsync(call, TestContext.Current.CancellationToken);

        approval.LastMessage.Should().Contain("2 file(s)");
        approval.LastMessage.Should().Contain("staged + unstaged tracked");
        approval.LastMessage.Should().Contain("file1.txt").And.Contain("file2.txt");
    }

    [Fact]
    public async Task Commit_Should_CountFileOnce_When_StagedAndUnstaged()
    {
        using var tempRepo = new TempGitRepository();
        var approval = new SpyApprovalService();
        var tool = new GitTool(new WorkspacePathPolicy(tempRepo.Root), new ProcessCommandRunner(), approval, tempRepo.Root);
        tempRepo.WriteFile("file.txt", "first");
        await tempRepo.RunGitAsync("add", "file.txt");
        tempRepo.WriteFile("file.txt", "second");

        await tool.ExecuteAsync(CreateCall("git", """{ "operation": "commit", "message": "test(repo): add file", "all": true }"""), TestContext.Current.CancellationToken);

        approval.LastMessage.Should().Contain("1 file(s)").And.Contain("file.txt");
    }

    /// <summary>
    /// Without a word Git shows no difference and stages nothing for a name that is written in another case, also where the file system finds the file.
    /// </summary>
    [Fact]
    public async Task Paths_Should_FindWhatTheFileSystemFinds_When_TheyAreWrittenInAnotherCase()
    {
        using var tempRepo = new TempGitRepository();
        var tool = new GitTool(new WorkspacePathPolicy(tempRepo.Root), new ProcessCommandRunner(), new StubApprovalService(true), tempRepo.Root);
        tempRepo.WriteFile("src/App.cs", "class First;");
        await tempRepo.RunGitAsync("add", ".");
        await tempRepo.RunGitAsync("commit", "-m", "test(repo): initial");
        tempRepo.WriteFile("src/App.cs", "class Second;");
        var isFound = File.Exists(Path.Combine(tempRepo.Root, "SRC", "app.cs"));

        var difference = await tool.ExecuteAsync(CreateCall("git", """{ "operation": "diff", "paths": ["SRC/app.cs"] }"""), TestContext.Current.CancellationToken);
        await tool.ExecuteAsync(CreateCall("git", """{ "operation": "add", "paths": ["SRC/app.cs"] }"""), TestContext.Current.CancellationToken);

        difference.Content.Contains("+class Second;", StringComparison.Ordinal).Should().Be(isFound);
        (await tempRepo.RunGitAsync("diff", "--cached", "--name-only")).Trim().Should().Be(isFound ? "src/App.cs" : string.Empty);
    }

    /// <summary>
    /// Git does not notice when a file gets its name in another case on a drive that does not tell the two apart. It goes on with the old name,
    /// so the name that it shows is not the one that the directory keeps.
    /// </summary>
    [Fact]
    public async Task Paths_Should_FindAFileByTheNameThatGitHas_When_TheDirectoryKeepsAnotherCase()
    {
        using var tempRepo = new TempGitRepository();
        var tool = new GitTool(new WorkspacePathPolicy(tempRepo.Root), new ProcessCommandRunner(), new StubApprovalService(true), tempRepo.Root);
        tempRepo.WriteFile("src/App.cs", "class First;");
        await tempRepo.RunGitAsync("add", ".");
        await tempRepo.RunGitAsync("commit", "-m", "test(repo): initial");
        File.Move(Path.Combine(tempRepo.Root, "src", "App.cs"), Path.Combine(tempRepo.Root, "src", "app.cs"));
        tempRepo.WriteFile("src/app.cs", "class Second;");

        var actual = await tool.ExecuteAsync(CreateCall("git", """{ "operation": "diff", "paths": ["src/App.cs"] }"""), TestContext.Current.CancellationToken);

        actual.Content.Should().Contain("-class First;");
    }
}

file sealed class TempGitRepository : IDisposable
{
    public string Root { get; }

    public TempGitRepository()
    {
        Root = Path.Combine(Path.GetTempPath(), "git-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Root);

        RunGitAsync("init").GetAwaiter().GetResult();
        RunGitAsync("config", "user.name", "Test User").GetAwaiter().GetResult();
        RunGitAsync("config", "user.email", "test@example.com").GetAwaiter().GetResult();
    }

    public void WriteFile(string relativePath, string content)
    {
        var fullPath = Path.Combine(Root, relativePath);
        var directory = Path.GetDirectoryName(fullPath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        File.WriteAllText(fullPath, content);
    }

    public async Task<string> RunGitAsync(params string[] arguments)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = "git",
            WorkingDirectory = Root,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false
        };

        foreach (var arg in arguments)
        {
            startInfo.ArgumentList.Add(arg);
        }

        using var process = Process.Start(startInfo)
            ?? throw new InvalidOperationException("Failed to start git process.");

        var output = await process.StandardOutput.ReadToEndAsync();
        await process.WaitForExitAsync();

        if (process.ExitCode != 0)
        {
            var error = await process.StandardError.ReadToEndAsync();
            throw new InvalidOperationException($"Git command failed: {error}");
        }

        return output;
    }

    public void Dispose()
    {
        if (Directory.Exists(Root))
        {
            foreach (var file in Directory.EnumerateFiles(Root, "*", SearchOption.AllDirectories))
            {
                File.SetAttributes(file, FileAttributes.Normal);
            }

            Directory.Delete(Root, true);
        }
    }
}

file sealed class ProcessCommandRunner : ICommandRunner
{
    public async Task<CommandResult> RunAsync(
        string fileName,
        IReadOnlyList<string> arguments,
        string workingDirectory,
        CancellationToken cancellationToken)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = fileName,
            WorkingDirectory = workingDirectory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false
        };

        foreach (var arg in arguments)
        {
            startInfo.ArgumentList.Add(arg);
        }

        using var process = Process.Start(startInfo);
        if (process == null)
        {
            return new CommandResult(1, "Failed to start process");
        }

        var outputTask = process.StandardOutput.ReadToEndAsync(cancellationToken);
        var errorTask = process.StandardError.ReadToEndAsync(cancellationToken);

        await process.WaitForExitAsync(cancellationToken);

        var output = await outputTask;
        var error = await errorTask;

        return new CommandResult(process.ExitCode, string.IsNullOrEmpty(error) ? output : error);
    }
}

file sealed class SpyApprovalService : IApprovalService
{
    public string? LastMessage { get; private set; }

    public Task<bool> RequestApprovalAsync(string toolName, string message, CancellationToken cancellationToken)
    {
        LastMessage = message;
        return Task.FromResult(true);
    }
}
