using System.Runtime.InteropServices;

namespace MTPR.Agent.ProviderSimulator.CommandLine;

/// <summary>
/// Turns the signals that ask a process to stop into a cancellation, so that the simulator closes its database and removes its endpoint file.
/// </summary>
internal sealed class StopSignal : IDisposable
{
    private readonly CancellationTokenSource source = new();
    private readonly PosixSignalRegistration interrupt;
    private readonly PosixSignalRegistration terminate;

    /// <summary>
    /// Starts to listen for the signals.
    /// </summary>
    public StopSignal()
    {
        interrupt = PosixSignalRegistration.Create(PosixSignal.SIGINT, Handle);
        terminate = PosixSignalRegistration.Create(PosixSignal.SIGTERM, Handle);
    }

    /// <summary>
    /// Gets the token that is cancelled when the process is asked to stop.
    /// </summary>
    public CancellationToken Token => source.Token;

    /// <summary>
    /// Handles a signal: the process keeps running until the command has ended by itself.
    /// </summary>
    internal void Handle(PosixSignalContext context)
    {
        context.Cancel = true;
        source.Cancel();
    }

    /// <inheritdoc />
    public void Dispose()
    {
        interrupt.Dispose();
        terminate.Dispose();
        source.Dispose();
    }
}
