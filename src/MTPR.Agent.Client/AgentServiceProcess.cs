using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Text;

namespace MTPR.Agent.Client;

/// <summary>
/// An agent service that a client started as a process of its own, as the desktop application does. The client reads the handshake
/// from the first line of the output of the service. When the client is done, it asks the service to stop, which closes its sessions
/// and ends their runs as cancelled, and it ends the process when the service does not stop in time.
/// </summary>
public sealed class AgentServiceProcess : IAsyncDisposable
{
    private const int longestReason = 500;

    private readonly Process process;
    private readonly ServiceProcessOptions options;
    private int disposed;

    private AgentServiceProcess(Process process, ServiceProcessOptions options, ServiceHandshake handshake)
    {
        this.process = process;
        this.options = options;
        Handshake = handshake;
        Id = process.Id;
        Exited = exitAsync(process);
    }

    /// <summary>
    /// Gets the version of the protocol, the address and the secret of the service.
    /// </summary>
    public ServiceHandshake Handshake { get; }

    /// <summary>
    /// Gets the identifier of the process of the service.
    /// </summary>
    public int Id { get; }

    /// <summary>
    /// Gets a task that completes with the exit code of the service when its process ended, also when nobody asked it to stop.
    /// </summary>
    public Task<int> Exited { get; }

    /// <summary>
    /// Starts a service and reads its handshake.
    /// </summary>
    /// <param name="options">The program, its options, and how long the client waits.</param>
    /// <param name="cancellationToken">Cancels the start; the process is ended then.</param>
    /// <returns>The service, which the caller disposes to stop it.</returns>
    /// <exception cref="AgentServiceException">
    /// The program cannot be started, it ended before its handshake, or it wrote no handshake of this version of the protocol in time.
    /// </exception>
    public static async Task<AgentServiceProcess> StartAsync(ServiceProcessOptions options, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(options);

        // The service reads nothing from its input. The input is a pipe all the same, so that the service never shares the input of its client.
        ProcessStartInfo start = new(options.FileName)
        {
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
            UseShellExecute = false,
            CreateNoWindow = true,
        };

        foreach (var argument in options.Arguments)
        {
            start.ArgumentList.Add(argument);
        }

        foreach (var variable in options.Environment)
        {
            start.Environment[variable.Key] = variable.Value;
        }

        Process process;

        try
        {
            process = Process.Start(start)!;
        }
        catch (Win32Exception exception)
        {
            throw new AgentServiceException($"The agent service '{options.FileName}' cannot be started. {exception.Message}", exception);
        }

        // What the service writes is read to its end, so that the service never waits for a reader.
        var errors = process.StandardError.ReadToEndAsync(CancellationToken.None);
        string? line;

        using (var waiting = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken))
        {
            waiting.CancelAfter(options.StartTimeout);

            try
            {
                line = await process.StandardOutput.ReadLineAsync(waiting.Token);
            }
            catch (OperationCanceledException)
            {
                await endAsync(process);
                cancellationToken.ThrowIfCancellationRequested();

                throw new AgentServiceException(string.Create(
                    CultureInfo.InvariantCulture,
                    $"The agent service wrote no handshake within {options.StartTimeout.TotalSeconds:0.###} second(s), so its process was ended."));
            }
        }

        if (line is null)
        {
            // The output ended without a line: the service could not start, and the first line of its error output says why.
            // The service writes its options after that line, which a user of an application has no use for.
            await process.WaitForExitAsync(CancellationToken.None);

            var code = process.ExitCode;
            var reason = (await errors).Trim().Split('\n')[0].TrimEnd();

            process.Dispose();

            throw new AgentServiceException(string.Create(
                CultureInfo.InvariantCulture,
                $"The agent service ended with the exit code {code} before its handshake. {shorten(reason)}").TrimEnd());
        }

        ServiceHandshake handshake;

        try
        {
            handshake = ServiceHandshake.Parse(line);
        }
        catch (FormatException exception)
        {
            await endAsync(process);

            throw new AgentServiceException(
                $"The program '{options.FileName}' wrote no handshake of the agent service as the first line of its output. {exception.Message}",
                exception);
        }

        _ = process.StandardOutput.ReadToEndAsync(CancellationToken.None);

        return new(process, options, handshake);
    }

    /// <summary>
    /// Stops the service: it is asked to stop, which closes its sessions, and its process is ended when it does not stop in time
    /// or cannot be asked any more.
    /// </summary>
    /// <returns>A task that completes when the process ended.</returns>
    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref disposed, 1) == 1)
        {
            return;
        }

        using (CancellationTokenSource patience = new(options.StopTimeout))
        {
            try
            {
                using AgentServiceClient client = new(Handshake, options.ClientName);

                await client.StopServiceAsync(patience.Token);
                await process.WaitForExitAsync(patience.Token);
            }
            catch (AgentServiceException)
            {
                // The service cannot be asked any more, for instance because its process ended already.
            }
            catch (OperationCanceledException)
            {
                // The service did not stop in time.
            }
        }

        // Ending a process that ended already changes nothing. The exit code is read before the process is put away.
        process.Kill(entireProcessTree: true);
        await Exited;
        process.Dispose();
    }

    private static async Task<int> exitAsync(Process process)
    {
        await process.WaitForExitAsync(CancellationToken.None);

        return process.ExitCode;
    }

    // Ends a process that did not become a service, with the processes that it started.
    private static async Task endAsync(Process process)
    {
        process.Kill(entireProcessTree: true);
        await process.WaitForExitAsync(CancellationToken.None);
        process.Dispose();
    }

    private static string shorten(string text) => text.Length <= longestReason ? text : text[..longestReason] + "...";
}
