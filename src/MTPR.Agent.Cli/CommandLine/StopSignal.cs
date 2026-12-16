using System.Runtime.InteropServices;

namespace MTPR.Agent.Cli.CommandLine;

/// <summary>
/// Turns Ctrl+C into a cancellation: the client asks the service to stop the run that it follows, and shows how the run ended.
/// </summary>
internal sealed class StopSignal : IDisposable
{
    private readonly CancellationTokenSource source = new();
    private readonly PosixSignalRegistration interrupt;

    /// <summary>
    /// Starts to listen for the signal.
    /// </summary>
    public StopSignal()
    {
        interrupt = PosixSignalRegistration.Create(PosixSignal.SIGINT, Handle);
    }

    /// <summary>
    /// Gets the token that is cancelled when the user presses Ctrl+C.
    /// </summary>
    public CancellationToken Token => source.Token;

    /// <summary>
    /// Handles the signal: the process keeps running until the run has ended.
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
        source.Dispose();
    }
}
