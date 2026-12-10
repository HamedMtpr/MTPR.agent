using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using MTPR.Agent.ProviderSimulator.Hosting;
using MTPR.Agent.ProviderSimulator.Models;
using MTPR.Agent.ProviderSimulator.Recordings;

namespace MTPR.Agent.ProviderSimulator;

/// <summary>
/// Talks to the control interface of a running simulator. A responder reads the waiting requests and answers them with it,
/// and a tool starts runs and moves recordings in and out.
/// </summary>
public sealed class SimulatorClient : IDisposable
{
    private const string root = "simulator/";

    private readonly HttpClient http;

    /// <summary>
    /// Initializes a client.
    /// </summary>
    /// <param name="address">The address that the simulator listens on.</param>
    public SimulatorClient(Uri address)
    {
        ArgumentNullException.ThrowIfNull(address);

        // A responder may wait long for the next request, so the caller ends a call with its token.
        http = new() { BaseAddress = address, Timeout = Timeout.InfiniteTimeSpan };
    }

    /// <summary>
    /// Asks the simulator what it serves.
    /// </summary>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The address, the database, the current run and the addresses for the providers.</returns>
    /// <exception cref="SimulatorException">No simulator answers at the address.</exception>
    public Task<SimulatorStatus> StatusAsync(CancellationToken cancellationToken = default) =>
        sendAsync<SimulatorStatus>(HttpMethod.Get, "status", body: null, cancellationToken)!;

    /// <summary>
    /// Lists the requests that wait for an answer.
    /// </summary>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The requests, the oldest first, each with what it adds to its conversation.</returns>
    public Task<IReadOnlyList<Exchange>> WaitingAsync(CancellationToken cancellationToken = default) =>
        sendAsync<IReadOnlyList<Exchange>>(HttpMethod.Get, "waiting", body: null, cancellationToken)!;

    /// <summary>
    /// Gets the oldest request that waits for an answer, and waits for one to arrive when there is none.
    /// </summary>
    /// <param name="wait">How long to wait for a request, at most an hour.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The request with its whole conversation, or <see langword="null"/> when none arrived in time.</returns>
    public Task<Exchange?> NextAsync(TimeSpan wait, CancellationToken cancellationToken = default) =>
        sendAsync<Exchange>(
            HttpMethod.Get,
            string.Create(CultureInfo.InvariantCulture, $"next?wait={wait.TotalSeconds}"),
            body: null,
            cancellationToken);

    /// <summary>
    /// Gets one exchange.
    /// </summary>
    /// <param name="id">The number of the exchange.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The exchange with its whole conversation.</returns>
    /// <exception cref="SimulatorException">No exchange has the number.</exception>
    public Task<Exchange> ExchangeAsync(long id, CancellationToken cancellationToken = default) =>
        sendAsync<Exchange>(HttpMethod.Get, string.Create(CultureInfo.InvariantCulture, $"exchanges/{id}"), body: null, cancellationToken)!;

    /// <summary>
    /// Answers a waiting request.
    /// </summary>
    /// <param name="id">The number of the request.</param>
    /// <param name="answer">The answer: the text of the model, or a failure.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The exchange with its answer.</returns>
    /// <exception cref="SimulatorException">The answer cannot be delivered, or the request does not exist or does not wait any more.</exception>
    public Task<Exchange> AnswerAsync(long id, SimulatedAnswer answer, CancellationToken cancellationToken = default) =>
        sendAsync<Exchange>(HttpMethod.Post, string.Create(CultureInfo.InvariantCulture, $"exchanges/{id}/answer"), answer, cancellationToken)!;

    /// <summary>
    /// Lists the runs of the store.
    /// </summary>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The runs, the oldest first.</returns>
    public Task<IReadOnlyList<SimulatorRun>> RunsAsync(CancellationToken cancellationToken = default) =>
        sendAsync<IReadOnlyList<SimulatorRun>>(HttpMethod.Get, "runs", body: null, cancellationToken)!;

    /// <summary>
    /// Starts a run, which becomes the run that new requests are recorded in.
    /// </summary>
    /// <param name="name">The name of the run; a name with the time of the start when omitted.</param>
    /// <param name="replay">The name of the recorded run that supplies the answers; a responder answers when omitted.</param>
    /// <param name="strict">Whether a request that departs from the recording is refused.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The run.</returns>
    /// <exception cref="SimulatorException">The name cannot be used or is taken, or the recorded run does not exist or still waits for an answer.</exception>
    public Task<SimulatorRun> StartRunAsync(string? name = null, string? replay = null, bool strict = false, CancellationToken cancellationToken = default) =>
        sendAsync<SimulatorRun>(HttpMethod.Post, "runs", new StartRunRequest { Name = name, Replay = replay, Strict = strict }, cancellationToken)!;

    /// <summary>
    /// Lists the exchanges of a run.
    /// </summary>
    /// <param name="run">The name of the run.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The exchanges in their order, each with what it adds to its conversation.</returns>
    /// <exception cref="SimulatorException">No run has the name.</exception>
    public Task<IReadOnlyList<Exchange>> ExchangesAsync(string run, CancellationToken cancellationToken = default) =>
        sendAsync<IReadOnlyList<Exchange>>(HttpMethod.Get, $"runs/{Uri.EscapeDataString(run)}/exchanges", body: null, cancellationToken)!;

    /// <summary>
    /// Gets a run as a recording.
    /// </summary>
    /// <param name="run">The name of the run.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The recording.</returns>
    /// <exception cref="SimulatorException">No run has the name, or a request of the run still waits for its answer.</exception>
    public Task<Recording> ExportAsync(string run, CancellationToken cancellationToken = default) =>
        sendAsync<Recording>(HttpMethod.Get, $"runs/{Uri.EscapeDataString(run)}/recording", body: null, cancellationToken)!;

    /// <summary>
    /// Stores a recording as a run, which a later run can replay.
    /// </summary>
    /// <param name="recording">The recording.</param>
    /// <param name="name">The name of the run. When omitted, the name in the recording is used, with a number when a run has it already.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The run.</returns>
    /// <exception cref="SimulatorException">The recording cannot be used, the name cannot be used, or a run has the name already.</exception>
    public Task<SimulatorRun> ImportAsync(Recording recording, string? name = null, CancellationToken cancellationToken = default) =>
        sendAsync<SimulatorRun>(
            HttpMethod.Post,
            name is null ? "recordings" : $"recordings?as={Uri.EscapeDataString(name)}",
            recording,
            cancellationToken)!;

    /// <inheritdoc />
    public void Dispose() => http.Dispose();

    private async Task<T?> sendAsync<T>(HttpMethod method, string path, object? body, CancellationToken cancellationToken)
        where T : class
    {
        using HttpRequestMessage request = new(method, root + path);

        if (body is not null)
        {
            request.Content = JsonContent.Create(body, body.GetType(), options: SimulatorJson.Compact);
        }

        HttpResponseMessage response;

        try
        {
            response = await http.SendAsync(request, cancellationToken);
        }
        catch (HttpRequestException exception)
        {
            throw new SimulatorException(SimulatorProblem.Unreachable, $"No simulator answers at {http.BaseAddress}.", exception);
        }

        using (response)
        {
            var text = await response.Content.ReadAsStringAsync(cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                throw new SimulatorException(
                    (SimulatorProblem)(int)response.StatusCode,
                    JsonSerializer.Deserialize<ControlEndpoint.ProblemBody>(text, SimulatorJson.Compact)!.Error);
            }

            return response.StatusCode == HttpStatusCode.NoContent ? null : JsonSerializer.Deserialize<T>(text, SimulatorJson.Compact);
        }
    }
}
