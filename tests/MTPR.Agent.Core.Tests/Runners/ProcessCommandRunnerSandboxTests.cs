using MTPR.Agent.Core.Exceptions;
using MTPR.Agent.Core.Models.Security;
using MTPR.Agent.Core.Options;
using MTPR.Agent.Core.Runners;
using MTPR.Agent.Core.Tests.Tools;

namespace MTPR.Agent.Core.Tests.Runners;

public sealed class ProcessCommandRunnerSandboxTests : WorkspaceTestBase
{
    private const string emptyBlob = "e69de29bb2d1d6434b8b29ae775ad8c2e48c5391";

    [Fact]
    public void Constructor_Should_Throw_When_TheSandboxIsMissing()
    {
        var act = () => new ProcessCommandRunner((SandboxOptions)null!);

        act.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public async Task RunAsync_Should_Throw_When_TheProgramIsNotAllowed()
    {
        var runner = new ProcessCommandRunner(new SandboxOptions(Root, allowedExecutables: ["dotnet"]));

        var act = () => runner.RunAsync("git", ["--version"], Root, TestContext.Current.CancellationToken);

        await act.Should().ThrowAsync<PolicyViolationException>().WithMessage("The sandbox does not allow the program 'git'.");
    }

    [Fact]
    public async Task RunAsync_Should_Throw_When_TheCommandStartsOutsideTheWorkspace()
    {
        var workspace = Directory.CreateDirectory(PathOf("workspace")).FullName;
        var runner = new ProcessCommandRunner(new SandboxOptions(workspace));

        var act = () => runner.RunAsync("git", ["--version"], Root, TestContext.Current.CancellationToken);

        await act.Should().ThrowAsync<PolicyViolationException>().WithMessage($"*'{Root}', which is outside the workspace.");
    }

    [Fact]
    public async Task RunAsync_Should_RunAnAllowedProgram_BelowTheWorkspace()
    {
        var directory = Directory.CreateDirectory(PathOf("src")).FullName;
        var runner = new ProcessCommandRunner(new SandboxOptions(Root));

        var actual = await runner.RunAsync("git", ["--version"], directory, TestContext.Current.CancellationToken);

        actual.ExitCode.Should().Be(0, actual.Output);
        actual.Output.Should().StartWith("git version");
    }

    [Fact]
    public async Task RunAsync_Should_GiveTheCommandOnlyTheListedVariables()
    {
        var suffix = Guid.NewGuid().ToString("N");
        var hidden = $"MTPR_TEST_HIDDEN_{suffix}";
        var listed = $"MTPR_TEST_LISTED_{suffix}";
        var project = await writeProbeAsync($"$({hidden})|$({listed})|$(MTPR_TEST_FIXED)|$(MSBUILDDISABLENODEREUSE)|$(CORECLR_ENABLE_PROFILING)");
        Environment.SetEnvironmentVariable(hidden, "secret");
        Environment.SetEnvironmentVariable(listed, "visible");

        try
        {
            var sandbox = new SandboxOptions(
                Root,
                inheritedVariables: [.. SandboxOptions.DefaultInheritedVariables, listed],
                variables: new Dictionary<string, string> { ["MTPR_TEST_FIXED"] = "fixed", ["CORECLR_ENABLE_PROFILING"] = "1" });
            var actual = await probeAsync(new ProcessCommandRunner(sandbox), project);

            // The variables that keep a command from hanging and from being profiled win over what the host sets.
            actual.Should().Be("|visible|fixed|1|0");
        }
        finally
        {
            Environment.SetEnvironmentVariable(hidden, null);
            Environment.SetEnvironmentVariable(listed, null);
        }
    }

    [Fact]
    public async Task RunAsync_Should_GiveTheCommandEveryVariable_When_NoSandboxIsGiven()
    {
        var name = $"MTPR_TEST_INHERITED_{Guid.NewGuid():N}";
        var project = await writeProbeAsync($"$({name})|$(GIT_TERMINAL_PROMPT)");
        Environment.SetEnvironmentVariable(name, "inherited");

        try
        {
            var actual = await probeAsync(new ProcessCommandRunner(), project);

            actual.Should().Be("inherited|0");
        }
        finally
        {
            Environment.SetEnvironmentVariable(name, null);
        }
    }

    [Fact]
    public async Task RunAsync_Should_KeepTheBeginningAndTheEndOfTheOutput_When_ItExceedsTheLimit()
    {
        var runner = new ProcessCommandRunner(new SandboxOptions(Root, maxOutputCharacters: 40));

        var actual = await runner.RunAsync("dotnet", ["--info"], Root, TestContext.Current.CancellationToken);

        actual.ExitCode.Should().Be(0);
        actual.Output.Should().MatchRegex(@"\[\d+ characters were removed here to keep the output within its limit\.\]");
    }

    [Fact]
    public async Task RunAsync_Should_StopTheCommand_When_ItExceedsTheTimeOfTheSandbox()
    {
        var runner = new ProcessCommandRunner(new SandboxOptions(Root, timeout: TimeSpan.FromTicks(1)));

        var actual = await runner.RunAsync("dotnet", ["--version"], Root, TestContext.Current.CancellationToken);

        actual.ExitCode.Should().Be(-1);
        actual.Output.Should().Contain("timeout");
    }

    [Fact]
    public async Task RunAsync_Should_ReportAStoppedCommand_WhenItsProcessHasEnded()
    {
        // On Windows a process holds its working directory until it has ended, so a directory that can be removed at once shows that it has.
        // A run on Windows showed the gap: the directory of a test was still held when the test removed it.
        var runner = new ProcessCommandRunner(new SandboxOptions(Root, timeout: TimeSpan.FromTicks(1)));
        using var cancelled = new CancellationTokenSource();

        await cancelled.CancelAsync();

        for (var attempt = 0; attempt < 10; attempt++)
        {
            var directory = Directory.CreateDirectory(PathOf("stopped")).FullName;

            var actual = await runner.RunAsync("dotnet", ["--version"], directory, TestContext.Current.CancellationToken);

            actual.ExitCode.Should().Be(-1);
            Directory.Delete(directory);

            // A command that its caller cancelled has ended as well when the call returns.
            directory = Directory.CreateDirectory(PathOf("cancelled")).FullName;

            var cancel = () => runner.RunAsync("dotnet", ["--version"], directory, cancelled.Token);

            await cancel.Should().ThrowAsync<OperationCanceledException>();
            Directory.Delete(directory);
        }
    }

    [Fact]
    public async Task RunAsync_Should_CloseTheInputOfTheCommand()
    {
        // Git reads the content from its input. An input that stays open would keep it waiting until the timeout.
        var runner = new ProcessCommandRunner(TimeSpan.FromMinutes(1));

        var actual = await runner.RunAsync("git", ["hash-object", "--stdin"], Root, TestContext.Current.CancellationToken);

        actual.ExitCode.Should().Be(0, actual.Output);
        actual.Output.Trim().Should().Be(emptyBlob);
    }

    [Fact]
    public async Task RunAsync_Should_StartTheCommandThroughTheLauncher_AndNameTheWorkspaceToIt()
    {
        // The launcher sets two variables from its arguments and then starts the command, as a sandbox tool is given the directories that it opens.
        var launcher = OperatingSystem.IsWindows()
            ? new SandboxLauncher("cmd.exe", ["/c", "set", "MTPR_WORKSPACE={workspace}", "&&", "set", "MTPR_DIRECTORY={workingDirectory}", "&&"])
            : new SandboxLauncher("env", ["MTPR_WORKSPACE={workspace}", "MTPR_DIRECTORY={workingDirectory}"]);
        var directory = Directory.CreateDirectory(PathOf("src")).FullName;
        var project = await writeProbeAsync("$(MTPR_WORKSPACE)|$(MTPR_DIRECTORY)");
        var runner = new ProcessCommandRunner(new SandboxOptions(Root, launcher: launcher));

        var actual = await runner.RunAsync(
            "dotnet",
            ["msbuild", project, "-nologo", "-getProperty:Probe"],
            directory,
            TestContext.Current.CancellationToken);

        actual.ExitCode.Should().Be(0, actual.Output);
        actual.Output.Trim().Split('|').Select(part => part.Trim()).Should().Equal(Root, directory);
    }

    private async Task<string> writeProbeAsync(string probe)
    {
        var project = PathOf("probe.proj");

        await File.WriteAllTextAsync(
            project,
            $"<Project><PropertyGroup><Probe>{probe}</Probe></PropertyGroup></Project>",
            TestContext.Current.CancellationToken);

        return project;
    }

    private async Task<string> probeAsync(ProcessCommandRunner runner, string project)
    {
        var result = await runner.RunAsync(
            "dotnet",
            ["msbuild", project, "-nologo", "-getProperty:Probe"],
            Root,
            TestContext.Current.CancellationToken);

        result.ExitCode.Should().Be(0, result.Output);

        return result.Output.Trim();
    }
}
