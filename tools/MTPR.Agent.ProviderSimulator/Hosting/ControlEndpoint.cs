using System.Globalization;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using MTPR.Agent.ProviderSimulator.Models;
using MTPR.Agent.ProviderSimulator.Recordings;

namespace MTPR.Agent.ProviderSimulator.Hosting;

/// <summary>
/// The control interface of the simulator over HTTP. A responder reads the waiting requests and answers them through it,
/// and a developer starts runs and moves recordings in and out. The commands of the simulator use it as well.
/// </summary>
internal sealed class ControlEndpoint
{
    private const string anyValue = "*";
    private const double longestWaitSeconds = 3600;

    private readonly IReadOnlyList<Route> routes;

    /// <summary>
    /// Initializes the operations of the interface.
    /// </summary>
    /// <param name="desk">Does what the operations ask for.</param>
    /// <param name="stopping">Cancelled when the simulator stops, so that nobody waits for a request that cannot arrive any more.</param>
    public ControlEndpoint(ExchangeDesk desk, CancellationToken stopping)
    {
        routes =
        [
            new("GET", "status", (context, _) => Task.FromResult<object?>(desk.Status($"{context.Request.Scheme}://{context.Request.Host}"))),
            new("GET", "waiting", (_, _) => Task.FromResult<object?>(desk.Waiting())),
            new("GET", "next", async (context, _) =>
            {
                using var left = CancellationTokenSource.CreateLinkedTokenSource(context.RequestAborted, stopping);

                return await desk.NextAsync(waitOf(context), left.Token);
            }),
            new("GET", "exchanges/*", (_, values) => Task.FromResult<object?>(desk.Find(numberOf(values[0])))),
            new("POST", "exchanges/*/answer", async (context, values) => desk.Answer(numberOf(values[0]), await readAsync<SimulatedAnswer>(context))),
            new("GET", "runs", (_, _) => Task.FromResult<object?>(desk.Runs())),
            new("POST", "runs", async (context, _) => start(desk, await readAsync<StartRunRequest>(context))),
            new("GET", "runs/*/exchanges", (_, values) => Task.FromResult<object?>(desk.ExchangesOf(values[0]))),
            new("GET", "runs/*/recording", (_, values) => Task.FromResult<object?>(desk.Export(values[0]))),
            new("POST", "recordings", async (context, _) => desk.Import(Recording.Parse(await textAsync(context)), context.Request.Query["as"])),
        ];
    }

    /// <summary>
    /// Answers one request to the control interface.
    /// </summary>
    /// <param name="context">The request and its response.</param>
    /// <param name="path">The path after the beginning of the control interface.</param>
    public async Task HandleAsync(HttpContext context, string path)
    {
        var segments = path.Split('/', StringSplitOptions.RemoveEmptyEntries);

        try
        {
            var (route, values) = routes
                .Select(route => (Route: route, Values: route.Match(context.Request.Method, segments)))
                .FirstOrDefault(match => match.Values is not null);

            if (route is null)
            {
                throw new SimulatorException(
                    SimulatorProblem.NotFound,
                    $"The control interface has no operation {context.Request.Method} {RequestRouter.ControlPath}{path}.");
            }

            if (await route.Handler(context, values!) is { } result)
            {
                await writeAsync(context, result);
            }
            else
            {
                context.Response.StatusCode = StatusCodes.Status204NoContent;
            }
        }
        catch (SimulatorException exception)
        {
            await WriteProblemAsync(context, exception.Problem, exception.Message);
        }
        catch (JsonException exception)
        {
            await WriteProblemAsync(context, SimulatorProblem.Invalid, $"The body cannot be read: {exception.Message}");
        }
        catch (OperationCanceledException)
        {
            // The simulator stops while a responder waits for a request. A responder that went away itself does not read this.
            await WriteProblemAsync(context, SimulatorProblem.Unreachable, "The provider simulator stops.");
        }
    }

    /// <summary>
    /// Answers a request with a problem. The status is the value of the problem.
    /// </summary>
    public static Task WriteProblemAsync(HttpContext context, SimulatorProblem problem, string message)
    {
        context.Response.StatusCode = (int)problem;

        return writeAsync(context, new ProblemBody(message));
    }

    private static Task writeAsync(HttpContext context, object value)
    {
        context.Response.ContentType = "application/json; charset=utf-8";

        return context.Response.WriteAsync(JsonSerializer.Serialize(value, value.GetType(), SimulatorJson.Readable));
    }

    private static SimulatorRun start(ExchangeDesk desk, StartRunRequest request) => desk.StartRun(request.Name, request.Replay, request.Strict);

    private static async Task<T> readAsync<T>(HttpContext context) =>
        await JsonSerializer.DeserializeAsync<T>(context.Request.Body, SimulatorJson.Compact, context.RequestAborted)
        ?? throw new SimulatorException(SimulatorProblem.Invalid, "The body is empty.");

    private static async Task<string> textAsync(HttpContext context)
    {
        using StreamReader reader = new(context.Request.Body);

        return await reader.ReadToEndAsync(context.RequestAborted);
    }

    private static long numberOf(string value) =>
        long.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var number)
            ? number
            : throw new SimulatorException(SimulatorProblem.Invalid, $"'{value}' is not the number of a request.");

    // How long the caller is ready to wait for a request to arrive; not at all when it does not say.
    private static TimeSpan waitOf(HttpContext context)
    {
        var text = context.Request.Query["wait"].ToString();

        if (text.Length == 0)
        {
            return TimeSpan.Zero;
        }

        return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var seconds) && seconds is >= 0 and <= longestWaitSeconds
            ? TimeSpan.FromSeconds(seconds)
            : throw new SimulatorException(SimulatorProblem.Invalid, $"The wait is a number of seconds from 0 to {longestWaitSeconds}.");
    }

    /// <summary>
    /// The body of an answer that reports a problem.
    /// </summary>
    /// <param name="Error">What went wrong, and what the caller can change.</param>
    internal sealed record ProblemBody(string Error);

    /// <summary>
    /// One operation of the interface. A part of the pattern that is a star takes any value.
    /// </summary>
    private sealed record Route(string Method, string Pattern, Func<HttpContext, string[], Task<object?>> Handler)
    {
        private readonly string[] parts = Pattern.Split('/');

        /// <returns>The values that the path has in the places of the stars, or <see langword="null"/> for another operation.</returns>
        public string[]? Match(string method, string[] segments) =>
            method == Method && segments.Length == parts.Length && parts.Zip(segments).All(pair => pair.First == anyValue || pair.First == pair.Second)
                ? [.. parts.Zip(segments).Where(pair => pair.First == anyValue).Select(pair => pair.Second)]
                : null;
    }
}
