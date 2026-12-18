using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text.Json;
using MTPR.Agent.ProviderSimulator.Models;
using MTPR.Agent.ProviderSimulator.Protocols;
using MTPR.Agent.ProviderSimulator.Recordings;
using MTPR.Agent.ProviderSimulator.Store;

namespace MTPR.Agent.ProviderSimulator.Hosting;

/// <summary>
/// Receives the requests of the providers, finds the answer of each one, and serves the responder. The answer comes from the recording
/// that the run replays, from the simulator itself for a request that is too long, or from a responder, for whom the call waits.
/// </summary>
internal sealed class ExchangeDesk
{
    private const int noAnswerInTime = 504;

    private readonly ExchangeStore store;
    private readonly SimulatorOptions options;
    private readonly TextWriter output;
    private readonly Lock gate = new();
    private readonly Dictionary<long, WaitingCall> waiting = [];
    private readonly ArrivalSignal arrivals = new();
    private RunState current;

    /// <summary>
    /// Starts the first run of the simulator. With a recording in the options, the recording is stored and the run replays it.
    /// </summary>
    /// <exception cref="SimulatorException">The name of the run cannot be used, or a run has it already.</exception>
    public ExchangeDesk(ExchangeStore store, SimulatorOptions options)
    {
        this.store = store;
        this.options = options;
        output = options.Output;

        StartRun(options.RunName, options.Replay is null ? null : Import(options.Replay, name: null).Name, options.Strict);
    }

    /// <summary>
    /// Gets the run that new requests are recorded in.
    /// </summary>
    public SimulatorRun CurrentRun => current.Run;

    /// <summary>
    /// Starts a run, which becomes the run that new requests are recorded in.
    /// </summary>
    /// <param name="name">The name of the run; a name with the time of the start when omitted.</param>
    /// <param name="replays">The name of the recorded run that supplies the answers; a responder answers when omitted.</param>
    /// <param name="strict">Whether a request that departs from the recording is refused.</param>
    /// <returns>The run.</returns>
    /// <exception cref="SimulatorException">The name cannot be used or is taken, or the recorded run does not exist or still waits for an answer.</exception>
    [MemberNotNull(nameof(current))]
    public SimulatorRun StartRun(string? name, string? replays, bool strict)
    {
        lock (gate)
        {
            var now = options.TimeProvider.GetUtcNow();
            ReplayCursor? cursor = null;

            if (replays is not null)
            {
                cursor = new(replays, store.ListExchanges(finished(replays).Id), strict, store.Conversation);
            }

            var run = store.CreateRun(
                name ?? store.FreeRunName(RunNames.At(now)),
                replays is null ? AnswerSources.Responder : AnswerSources.Replay,
                replays,
                strict,
                now) with { Current = true };

            current = new(run, cursor);
            output.WriteLine(replays is null
                ? $"Run '{run.Name}' started. A responder answers its requests."
                : $"Run '{run.Name}' started. The recording '{replays}' answers its requests.");

            return run;
        }
    }

    /// <summary>
    /// Stores a request and finds its answer. A request that a responder has to answer waits here.
    /// </summary>
    /// <param name="profile">The provider that the request was sent to.</param>
    /// <param name="call">The request.</param>
    /// <param name="left">Cancelled when the caller goes away or the simulator stops.</param>
    /// <returns>What the caller gets.</returns>
    public Task<Delivery> ReceiveAsync(ProviderProfile profile, ProviderCall call, CancellationToken left)
    {
        lock (gate)
        {
            var (run, replay) = current;
            var exchange = store.AddExchange(run.Id, profile.Name, call, options.TimeProvider.GetUtcNow());

            output.WriteLine(
                $"Request {exchange.Id}: call {exchange.Sequence} of the run '{run.Name}' to '{profile.Name}', model '{call.Model}', about {exchange.PromptTokens} tokens.");

            // A recording decides about every request of its run, also about one that would be too long.
            if (replay is not null)
            {
                var (answer, departure) = replay.Next(exchange);

                return Task.FromResult(finish(exchange, call, ExchangeStates.Answered, answer, AnswerSources.Replay, departure, departure is not null));
            }

            if (exchange.PromptTokens > options.ContextTokens)
            {
                return Task.FromResult(finish(
                    exchange,
                    call,
                    ExchangeStates.Answered,
                    SimulatedAnswer.Failing(FailureKind.TooLong),
                    AnswerSources.Simulator,
                    $"The request has about {exchange.PromptTokens} tokens, and the context of the simulated model has {options.ContextTokens}.",
                    departed: false));
            }

            WaitingCall waiter = new(exchange, call);

            waiting.Add(exchange.Id, waiter);

            // Whoever comes first takes the call out of the list: the responder, the end of the wait, or the caller that goes away.
            var timer = options.TimeProvider.CreateTimer(
                _ => settle(
                    exchange.Id,
                    ExchangeStates.Expired,
                    new() { Failure = new() { Kind = FailureKind.Status, Status = noAnswerInTime, Message = "No responder answered the request in time." } },
                    AnswerSources.Simulator,
                    string.Create(CultureInfo.InvariantCulture, $"No responder answered within {options.AnswerWait.TotalSeconds:0.###} second(s).")),
                state: null,
                options.AnswerWait,
                Timeout.InfiniteTimeSpan);
            var registration = left.Register(() => settle(
                exchange.Id,
                ExchangeStates.Abandoned,
                SimulatedAnswer.Failing(FailureKind.Disconnect),
                AnswerSources.Simulator,
                "The caller went away, or the simulator stopped, before there was an answer."));

            arrivals.Raise();

            return deliverAsync(waiter, timer, registration);
        }
    }

    /// <summary>
    /// Gives a waiting request the answer of a responder.
    /// </summary>
    /// <returns>The exchange with its answer.</returns>
    /// <exception cref="SimulatorException">The answer cannot be delivered, or the request does not exist or does not wait any more.</exception>
    public Exchange Answer(long exchangeId, SimulatedAnswer answer)
    {
        if (answer.Problem() is { } problem)
        {
            throw new SimulatorException(SimulatorProblem.Invalid, problem);
        }

        _ = stored(exchangeId);

        return settle(exchangeId, ExchangeStates.Answered, answer, AnswerSources.Responder, note: null)
            ? stored(exchangeId)
            : throw new SimulatorException(SimulatorProblem.Conflict, $"Request {exchangeId} does not wait for an answer.");
    }

    /// <summary>
    /// Finds the oldest request that waits for an answer, and waits for one to arrive when there is none.
    /// </summary>
    /// <returns>The request with its whole conversation, or <see langword="null"/> when none arrived in time.</returns>
    public async Task<Exchange?> NextAsync(TimeSpan wait, CancellationToken cancellationToken)
    {
        var arrival = arrivals.Next;

        if (store.ListWaiting().Count == 0)
        {
            try
            {
                await arrival.WaitAsync(wait, options.TimeProvider, cancellationToken);
            }
            catch (TimeoutException)
            {
                return null;
            }
        }

        return store.ListWaiting().Select(withConversation).FirstOrDefault();
    }

    /// <returns>The exchange with its whole conversation.</returns>
    /// <exception cref="SimulatorException">No exchange has the number.</exception>
    public Exchange Find(long exchangeId) => withConversation(stored(exchangeId));

    /// <returns>The requests that wait for an answer, the oldest first, each with what it adds to its conversation.</returns>
    public IReadOnlyList<Exchange> Waiting() => store.ListWaiting();

    /// <returns>The exchanges of a run in their order, each with what it adds to its conversation.</returns>
    /// <exception cref="SimulatorException">No run has the name.</exception>
    public IReadOnlyList<Exchange> ExchangesOf(string runName) => store.ListExchanges(find(runName).Id);

    /// <returns>Every run, the oldest first.</returns>
    public IReadOnlyList<SimulatorRun> Runs() => [.. store.ListRuns().Select(run => run with { Current = run.Id == current.Run.Id })];

    /// <returns>What the simulator says about itself.</returns>
    public SimulatorStatus Status(string address) =>
        new()
        {
            Address = address,
            Database = store.DatabasePath,
            Run = current.Run.Name,
            Waiting = store.ListWaiting().Count,
            Providers = ProviderProfile.All.ToDictionary(profile => profile.Name, profile => $"{address}/{profile.BasePath}"),
        };

    /// <summary>
    /// Writes a run as a recording.
    /// </summary>
    /// <exception cref="SimulatorException">No run has the name, or a request of the run still waits for its answer.</exception>
    public Recording Export(string runName) =>
        new()
        {
            Run = runName,
            Exchanges =
            [
                .. store.ListExchanges(finished(runName).Id).Select(exchange => new RecordedExchange
                {
                    Provider = exchange.Provider,
                    Model = exchange.Model,
                    Streamed = exchange.Streamed,
                    OfferedTools = offersTools(exchange.Parameters),
                    Extends = exchange.Extends,
                    Added = exchange.Added,
                    Answer = exchange.Answer,
                }),
            ],
        };

    // A request of the agent offers its tools in the body; an imported request keeps what its recording said about them.
    private static bool offersTools(JsonElement parameters) =>
        OfferedTool.From(parameters).Count > 0 || parameters.TryGetProperty(ExchangeStore.OfferedToolsParameter, out _);

    /// <summary>
    /// Stores a recording as a run.
    /// </summary>
    /// <param name="recording">The recording.</param>
    /// <param name="name">The name of the run. When omitted, the name in the recording is used, with a number when a run has it already.</param>
    /// <returns>The run.</returns>
    /// <exception cref="SimulatorException">The name cannot be used, or a run has it already.</exception>
    public SimulatorRun Import(Recording recording, string? name)
    {
        var run = store.ImportRun(name ?? store.FreeRunName(recording.Run ?? AnswerSources.Recording), recording, options.TimeProvider.GetUtcNow());

        output.WriteLine($"The recording '{run.Name}' with {run.Exchanges} exchange(s) was stored.");

        return run;
    }

    private static async Task<Delivery> deliverAsync(WaitingCall waiter, ITimer timer, CancellationTokenRegistration registration)
    {
        await using (timer)
        await using (registration)
        {
            return await waiter.Completion.Task;
        }
    }

    private bool settle(long exchangeId, string state, SimulatedAnswer answer, string answeredBy, string? note)
    {
        lock (gate)
        {
            if (!waiting.Remove(exchangeId, out var waiter))
            {
                return false;
            }

            waiter.Completion.SetResult(finish(waiter.Exchange, waiter.Call, state, answer, answeredBy, note, departed: false));

            return true;
        }
    }

    private Delivery finish(Exchange exchange, ProviderCall call, string state, SimulatedAnswer answer, string answeredBy, string? note, bool departed)
    {
        var now = options.TimeProvider.GetUtcNow();
        var text = answer.Text ?? string.Empty;
        var finishReason = answer.Finish;

        // A provider cuts an answer off at the token limit of the request.
        if (call.MaxOutputTokens is { } limit && TokenEstimate.Of(text.Length) > limit)
        {
            text = TextPieces.Cut(text, limit * TokenEstimate.CharactersPerToken);
            finishReason = AnswerFinish.Length;
        }

        var completionTokens = answer.Failure is null ? TokenEstimate.Of(text.Length) : 0;
        var stored = store.Finish(exchange.Id, state, answer, answeredBy, note, departed, completionTokens, now);

        output.WriteLine(answer.Failure is null
            ? $"Request {exchange.Id}: answered by '{answeredBy}' with about {completionTokens} tokens.{noteOf(note)}"
            : $"Request {exchange.Id}: failed by '{answeredBy}' as '{answer.Failure.Kind}'.{noteOf(note)}");

        // An answer is text in the form of the text protocol. For a request that offers tools in its native form, its calls go as calls of the protocol.
        var (delivered, calls) = call.Tools.Count > 0 ? NativeCalls.Split(text, exchange.Sequence) : (text, []);

        return new(stored, answer, new(exchange.Id, delivered, finishReason, exchange.PromptTokens, completionTokens, now.ToUnixTimeSeconds()) { Calls = calls });
    }

    private static string noteOf(string? note) => note is null ? string.Empty : $" {note}";

    private Exchange withConversation(Exchange exchange) => exchange with { Messages = store.Conversation(exchange) };

    private Exchange stored(long exchangeId) =>
        store.FindExchange(exchangeId) ?? throw new SimulatorException(SimulatorProblem.NotFound, $"No request has the number {exchangeId}.");

    private SimulatorRun find(string runName) =>
        store.FindRun(runName) ?? throw new SimulatorException(SimulatorProblem.NotFound, $"No run has the name '{runName}'.");

    // A run whose requests all have their answers can be written as a recording and replayed.
    private SimulatorRun finished(string runName)
    {
        var run = find(runName);

        return run.Waiting == 0
            ? run
            : throw new SimulatorException(SimulatorProblem.Conflict, $"A request of the run '{runName}' still waits for its answer.");
    }

    private sealed record RunState(SimulatorRun Run, ReplayCursor? Replay);

    private sealed record WaitingCall(Exchange Exchange, ProviderCall Call)
    {
        public TaskCompletionSource<Delivery> Completion { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }
}
