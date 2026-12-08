using MTPR.Agent.Core.Runners;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Runners;

public sealed class ProcessCommandRunnerTests : UnitTest
{
    private readonly ProcessCommandRunner runner = new();

    [Fact]
    public async Task RunAsync_Should_ReturnOutput_When_CommandSucceeds()
    {
        var actual = await runner.RunAsync(
            "dotnet",
            ["--version"],
            Environment.CurrentDirectory,
            TestContext.Current.CancellationToken);

        actual.ExitCode.Should().Be(0);
        actual.Output.Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task RunAsync_Should_ReturnExitCode_When_CommandFails()
    {
        var actual = await runner.RunAsync(
            "dotnet",
            ["mtpr-unknown-command"],
            Environment.CurrentDirectory,
            TestContext.Current.CancellationToken);

        actual.ExitCode.Should().NotBe(0);
    }

    [Fact]
    public async Task RunAsync_Should_Throw_When_Cancelled()
    {
        using var source = new CancellationTokenSource();
        await source.CancelAsync();

        var act = () => runner.RunAsync("dotnet", ["--version"], Environment.CurrentDirectory, source.Token);

        await act.Should().ThrowAsync<OperationCanceledException>();
    }

    [Fact]
    public async Task RunAsync_Should_ReturnFailure_When_TimeoutExceeded()
    {
        var timedRunner = new ProcessCommandRunner(TimeSpan.Zero);

        var actual = await timedRunner.RunAsync(
            "dotnet",
            ["--version"],
            Environment.CurrentDirectory,
            TestContext.Current.CancellationToken);

        actual.ExitCode.Should().Be(-1);
        actual.Output.Should().Contain("timeout");
    }

    [Fact]
    public async Task RunAsync_Should_DisableBuildServers_When_CommandRuns()
    {
        var directory = Directory.CreateTempSubdirectory();
        var project = Path.Combine(directory.FullName, "probe.proj");
        await File.WriteAllTextAsync(
            project,
            """
            <Project>
              <PropertyGroup>
                <Probe>$(MSBUILDDISABLENODEREUSE)/$(UseSharedCompilation)</Probe>
              </PropertyGroup>
            </Project>
            """,
            TestContext.Current.CancellationToken);

        try
        {
            var actual = await runner.RunAsync(
                "dotnet",
                ["msbuild", project, "-nologo", "-getProperty:Probe"],
                directory.FullName,
                TestContext.Current.CancellationToken);

            actual.Output.Trim().Should().Be("1/false");
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task RunAsync_Should_DisableProfilers_When_CommandRuns()
    {
        var directory = Directory.CreateTempSubdirectory();
        var project = Path.Combine(directory.FullName, "probe.proj");
        await File.WriteAllTextAsync(
            project,
            """
            <Project>
              <PropertyGroup>
                <Profiling>$(DOTNET_ENABLE_PROFILING)/$(CORECLR_ENABLE_PROFILING)/$(COR_ENABLE_PROFILING)</Profiling>
                <Notification>$(DOTNET_ENABLE_NOTIFICATION_PROFILERS)/$(CORECLR_ENABLE_NOTIFICATION_PROFILERS)</Notification>
                <Probe>$(Profiling)/$(Notification)</Probe>
              </PropertyGroup>
            </Project>
            """,
            TestContext.Current.CancellationToken);

        try
        {
            var actual = await runner.RunAsync(
                "dotnet",
                ["msbuild", project, "-nologo", "-getProperty:Probe"],
                directory.FullName,
                TestContext.Current.CancellationToken);

            actual.Output.Trim().Should().Be("0/0/0/0/0");
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }
}
