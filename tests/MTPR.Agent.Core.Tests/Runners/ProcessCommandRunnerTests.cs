using MTPR.Agent.Core.Runners;
using Mtpr.TestUtilities;

namespace MTPR.Agent.Core.Tests.Runners;

public sealed class ProcessCommandRunnerTests : UnitTest
{
    private readonly ProcessCommandRunner _runner = new();

    [Fact]
    public async Task RunAsync_Should_ReturnOutput_When_CommandSucceeds()
    {
        var actual = await _runner.RunAsync(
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
        var actual = await _runner.RunAsync(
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

        var act = () => _runner.RunAsync("dotnet", ["--version"], Environment.CurrentDirectory, source.Token);

        await act.Should().ThrowAsync<OperationCanceledException>();
    }
}
