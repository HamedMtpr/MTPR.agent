using System.Runtime.InteropServices;
using MTPR.Agent.ProviderSimulator.CommandLine;
using Mtpr.TestUtilities;

namespace MTPR.Agent.ProviderSimulator.Tests.CommandLine;

public sealed class StopSignalTests : UnitTest
{
    [Theory]
    [InlineData(PosixSignal.SIGINT)]
    [InlineData(PosixSignal.SIGTERM)]
    public void Handle_Should_TurnASignalIntoACancellation_AndKeepTheProcessRunning(PosixSignal signal)
    {
        using StopSignal stop = new();
        PosixSignalContext context = new(signal);

        stop.Token.IsCancellationRequested.Should().BeFalse();

        stop.Handle(context);

        stop.Token.IsCancellationRequested.Should().BeTrue();
        context.Cancel.Should().BeTrue();
    }
}
