using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Primitives;
using MTPR.Agent.Client;
using MTPR.Agent.Core.Models.Engineering;
using MTPR.Agent.Core.Options;
using MTPR.Agent.Hosting;
using MTPR.Agent.Service.Settings;

namespace MTPR.Agent.Service.Protocol;

/// <summary>
/// Answers the requests of the protocol: it lets through only what the access guard lets through, finds the command of a path,
/// and answers what cannot be done with a status and a message.
/// </summary>
/// <param name="sessions">The sessions of the service.</param>
/// <param name="settings">The settings of the runs.</param>
/// <param name="providers">The provider that the runs call.</param>
/// <param name="check">Checks the connection to the provider.</param>
/// <param name="description">What the service says about itself.</param>
/// <param name="models">Creates the model of a run, and says who answers it.</param>
/// <param name="secret">The secret of the service.</param>
/// <param name="stop">Asks the service to stop.</param>
internal sealed partial class RequestRouter(
    SessionHost sessions,
    SettingsStore settings,
    ProviderStore providers,
    ConnectionCheck check,
    ServiceDescription description,
    Func<RunModel> models,
    string secret,
    Action stop)
{
    // A client that does not name itself is recorded under this name.
    private const string unnamed = "client";

    private static readonly IReadOnlyList<ProviderInfo> known =
        [.. ProviderCatalog.Names.Select(name => new ProviderInfo(name, ProviderCatalog.AddressOf(name), ProviderCatalog.NeedsKey(name)))];

    /// <summary>
    /// Answers a request.
    /// </summary>
    /// <param name="context">The request and its answer.</param>
    /// <returns>A task that completes when the answer is written.</returns>
    public async Task HandleAsync(HttpContext context)
    {
        if (AccessGuard.Refusal(context, secret) is { } refusal)
        {
            await writeErrorAsync(context, refusal.Status, refusal.Reason);

            return;
        }

        try
        {
            await routeAsync(context);
        }
        catch (ProtocolException exception)
        {
            await writeErrorAsync(context, exception.Status, exception.Message);
        }
        catch (HostingException exception)
        {
            await writeErrorAsync(context, exception.Problem == HostingProblem.Conflict ? StatusCodes.Status409Conflict : StatusCodes.Status400BadRequest, exception.Message);
        }
    }

    [GeneratedRegex("^[A-Za-z0-9][A-Za-z0-9._-]{0,63}$")]
    private static partial Regex clientName();

    private Task routeAsync(HttpContext context)
    {
        var method = context.Request.Method;
        var client = clientOf(context.Request);
        string[] path = [.. context.Request.Path.ToString().Split('/', StringSplitOptions.RemoveEmptyEntries).Select(Uri.UnescapeDataString)];

        return path switch
        {
            ["v1", "service"] => only(method, HttpMethods.Get, () => writeAsync(context, StatusCodes.Status200OK, describe())),
            ["v1", "service", "stop"] => only(method, HttpMethods.Post, () => stopAsync(context)),
            ["v1", "service", "providers"] => only(method, HttpMethods.Get, () => writeAsync(context, StatusCodes.Status200OK, known)),
            ["v1", "service", "providers", var provider, "key"] => only(method, HttpMethods.Put, () => changeKeyAsync(context, provider)),
            ["v1", "service", "provider"] => only(method, HttpMethods.Put, () => changeProviderAsync(context)),
            ["v1", "service", "check"] => only(method, HttpMethods.Post, () => checkAsync(context)),
            ["v1", "settings"] => method switch
            {
                "GET" => writeAsync(context, StatusCodes.Status200OK, settings.Describe()),
                "PUT" => changeSettingsAsync(context),
                "PATCH" => updateSettingsAsync(context),
                _ => notAllowed(),
            },
            ["v1", "workspace"] => only(method, HttpMethods.Get, () => writeAsync(context, StatusCodes.Status200OK, workspaceOf(context.Request))),
            ["v1", "sessions"] => method switch
            {
                "GET" => writeAsync(context, StatusCodes.Status200OK, sessions.Sessions.Select(ProtocolMapper.SessionOf).ToList()),
                "POST" => openAsync(context),
                _ => notAllowed(),
            },
            ["v1", "sessions", var session] => method switch
            {
                "GET" => writeAsync(context, StatusCodes.Status200OK, ProtocolMapper.SessionOf(sessionOf(session))),
                "DELETE" => closeAsync(context, session),
                _ => notAllowed(),
            },
            ["v1", "sessions", var session, "release"] => only(method, HttpMethods.Post, () => releaseAsync(context, session)),
            ["v1", "sessions", var session, "settings"] => method switch
            {
                "GET" => writeAsync(context, StatusCodes.Status200OK, settings.Describe(sessionOf(session))),
                "PUT" => changeSettingsAsync(context, sessionOf(session)),
                "PATCH" => updateSettingsAsync(context, sessionOf(session)),
                _ => notAllowed(),
            },
            ["v1", "sessions", var session, "events"] => only(method, HttpMethods.Get, () => streamAsync(context, sessionOf(session))),
            ["v1", "sessions", var session, "runs"] => only(method, HttpMethods.Post, () => startAsync(context, sessionOf(session), client)),
            ["v1", "sessions", var session, "runs", var run] =>
                only(method, HttpMethods.Get, () => writeAsync(context, StatusCodes.Status200OK, ProtocolMapper.RunOf(runOf(session, run)))),
            ["v1", "sessions", var session, "runs", var run, "stop"] => only(method, HttpMethods.Post, () => stopRunAsync(context, runOf(session, run))),
            ["v1", "sessions", var session, "runs", var run, "approvals", var approval] =>
                only(method, HttpMethods.Post, () => answerAsync(context, runOf(session, run), approval, client)),
            _ => throw new ProtocolException(StatusCodes.Status404NotFound, "The agent service has no such path. The paths of the protocol start with /v1/."),
        };
    }

    private static Task only(string method, string expected, Func<Task> command) => method == expected ? command() : notAllowed();

    private static Task notAllowed() =>
        throw new ProtocolException(StatusCodes.Status405MethodNotAllowed, "The path does not take requests of this method.");

    private static string clientOf(HttpRequest request)
    {
        var named = request.Headers[ServiceProtocol.ClientHeader].ToString();

        if (named.Length == 0)
        {
            return unnamed;
        }

        return clientName().IsMatch(named)
            ? named
            : throw new ProtocolException(
                StatusCodes.Status400BadRequest,
                $"The name of a client in the header {ServiceProtocol.ClientHeader} consists of 1 to 64 letters, digits, dots, hyphens and underscores.");
    }

    private ServiceInfo describe()
    {
        var provider = providers.Current;

        return new(
            ServiceProtocol.Version,
            description.Agent,
            provider.Provider,
            provider.Address,
            provider.KeySet,
            settings.Model(),
            description.ApprovalTimeoutSeconds,
            sessions.Sessions.Count)
        {
            KeyVariable = provider.KeyVariable,
            KeyRevision = provider.KeyRevision,
        };
    }

    private async Task changeProviderAsync(HttpContext context)
    {
        providers.Change(await readAsync<ProviderRequest>(context));

        await writeAsync(context, StatusCodes.Status200OK, describe());
    }

    private async Task changeKeyAsync(HttpContext context, string provider)
    {
        providers.ChangeKey(provider, await readAsync<KeyRequest>(context));

        await writeAsync(context, StatusCodes.Status200OK, describe());
    }

    private async Task checkAsync(HttpContext context) => await writeAsync(context, StatusCodes.Status200OK, await check.RunAsync());

    private async Task stopAsync(HttpContext context)
    {
        // The answer goes out first, so that the client learns that the service stops before its connection ends.
        await writeAsync(context, StatusCodes.Status202Accepted, new JsonObject());
        stop();
    }

    private async Task changeSettingsAsync(HttpContext context)
    {
        var changes = await readAsync<JsonObject>(context);

        await writeAsync(context, StatusCodes.Status200OK, settings.Change(changes));
    }

    private async Task changeSettingsAsync(HttpContext context, Session session)
    {
        session.ChangeSettings(await readAsync<JsonObject>(context));

        await writeAsync(context, StatusCodes.Status200OK, settings.Describe(session));
    }

    private async Task updateSettingsAsync(HttpContext context)
    {
        var update = await readAsync<JsonObject>(context);

        await writeAsync(context, StatusCodes.Status200OK, settings.Update(update));
    }

    private async Task updateSettingsAsync(HttpContext context, Session session)
    {
        session.UpdateSettings(await readAsync<JsonObject>(context));

        await writeAsync(context, StatusCodes.Status200OK, settings.Describe(session));
    }

    // Only the service knows which paths lead to one directory, so a client asks it for the session of a workspace.
    private WorkspaceInfo workspaceOf(HttpRequest request) =>
        new(sessions.FindByWorkspace(fullPathOf(request.Query["path"].ToString(), "workspace")) is { } session ? ProtocolMapper.SessionOf(session) : null);

    private async Task openAsync(HttpContext context)
    {
        var request = await readAsync<OpenSessionRequest>(context);
        SessionOptions options = new()
        {
            Workspace = fullPathOf(request.Workspace, "workspace"),
            Settings = settings,
            Knowledge = request.Knowledge is { } knowledge ? knowledgeOf(knowledge) : null,
            CheckpointDirectory = request.Checkpoints is { } checkpoints ? fullPathOf(checkpoints, "checkpoint directory") : null,
        };

        // A client that does not ask to join a session learns that the workspace has one, and does not get the conversation of somebody else.
        var (session, opened) = request.Join ? sessions.OpenOrJoin(options) : (sessions.Open(options), true);

        if (opened)
        {
            context.Response.Headers.Location = "/v1/sessions/" + session.Id;
        }

        await writeAsync(context, opened ? StatusCodes.Status201Created : StatusCodes.Status200OK, ProtocolMapper.SessionOf(session));
    }

    private async Task closeAsync(HttpContext context, string session)
    {
        if (!await sessions.CloseAsync(session))
        {
            throw notFound(session);
        }

        context.Response.StatusCode = StatusCodes.Status204NoContent;
    }

    // A client that asked first whether a session is used, and closed it afterwards, would stop a run that starts between the two requests.
    private Task releaseAsync(HttpContext context, string session) =>
        writeAsync(context, StatusCodes.Status200OK, new ReleaseInfo(sessions.Release(session) ?? throw notFound(session)));

    private async Task startAsync(HttpContext context, Session session, string client)
    {
        var task = taskOf(await readAsync<TaskRequest>(context));
        var (model, service, _, _) = models();
        var run = session.Start(task, model, client, service);

        context.Response.Headers.Location = $"/v1/sessions/{session.Id}/runs/{run.Id}";
        await writeAsync(context, StatusCodes.Status201Created, ProtocolMapper.RunOf(run));
    }

    private static Task stopRunAsync(HttpContext context, SessionRun run)
    {
        run.Stop();

        return writeAsync(context, StatusCodes.Status202Accepted, ProtocolMapper.RunOf(run));
    }

    private static async Task answerAsync(HttpContext context, SessionRun run, string approval, string client)
    {
        var answer = await readAsync<AnswerRequest>(context);

        await (run.Answer(approval, answer.Approved, client) switch
        {
            ApprovalAnswerOutcome.Accepted => writeAsync(context, StatusCodes.Status200OK, new AnswerInfo(ServiceProtocol.NameOf(ApprovalAnswerOutcome.Accepted))),
            ApprovalAnswerOutcome.NotWaiting => throw new ProtocolException(
                StatusCodes.Status409Conflict,
                $"The request for approval '{approval}' does not wait for an answer any more."),
            _ => throw new ProtocolException(StatusCodes.Status404NotFound, $"The run '{run.Id}' has no request for approval '{approval}'."),
        });
    }

    // The events go out as Server-Sent Events. A client that connects again names the last event that it has, in the header of the standard
    // or in the query, and gets every event after it.
    private static async Task streamAsync(HttpContext context, Session session)
    {
        var after = Math.Max(numberOf(context.Request.Query["after"]), numberOf(context.Request.Headers["Last-Event-ID"]));
        var response = context.Response;

        response.StatusCode = StatusCodes.Status200OK;
        response.ContentType = ServiceProtocol.EventStream;
        response.Headers.CacheControl = "no-cache";
        await response.Body.FlushAsync(context.RequestAborted);

        // The events of a session that is closed end after the end of its run, also when the service stops, which closes its sessions first.
        // A client that connects again then learns that the session is gone. A client that goes away cancels the reading, and the request ends with it.
        await foreach (var happened in session.ReadEventsAsync(after, context.RequestAborted))
        {
            var message = ProtocolMapper.EventOf(happened);

            await response.WriteAsync(
                $"id: {message.Sequence}\nevent: {message.Type}\ndata: {JsonSerializer.Serialize(message, ServiceProtocol.Json)}\n\n",
                context.RequestAborted);
            await response.Body.FlushAsync(context.RequestAborted);
        }
    }

    private Session sessionOf(string session) => sessions.Find(session) ?? throw notFound(session);

    private SessionRun runOf(string session, string run) =>
        sessionOf(session).FindRun(run) ?? throw new ProtocolException(StatusCodes.Status404NotFound, $"The session '{session}' has no run '{run}'.");

    private static ProtocolException notFound(string session) =>
        new(StatusCodes.Status404NotFound, $"The agent service has no open session '{session}'.");

    private static SessionTask taskOf(TaskRequest request)
    {
        try
        {
            return request.Kind switch
            {
                "message" => SessionTask.Message(request.Text, request.NewConversation),
                "coding" => SessionTask.Coding(request.Text),
                "engineering" => SessionTask.Engineering(request.Text, engineeringKindOf(request.EngineeringKind), request.Target ?? string.Empty, request.Identifier),
                "continuation" => SessionTask.Continue(request.Identifier ?? string.Empty),
                _ => throw new ProtocolException(StatusCodes.Status400BadRequest, "The kind of a task is message, coding, engineering or continuation."),
            };
        }
        catch (ArgumentException exception)
        {
            throw new ProtocolException(StatusCodes.Status400BadRequest, exception.Message);
        }
    }

    private static EngineeringTaskKind engineeringKindOf(string? name)
    {
        if (name is null)
        {
            return EngineeringTaskKind.General;
        }

        return Enum.GetNames<EngineeringTaskKind>().FirstOrDefault(known => string.Equals(known, name, StringComparison.OrdinalIgnoreCase)) is { } found
            ? Enum.Parse<EngineeringTaskKind>(found)
            : throw new ProtocolException(StatusCodes.Status400BadRequest, $"The kind of an engineering task '{name}' is not known.");
    }

    private static KnowledgeOptions knowledgeOf(KnowledgeRequest knowledge) =>
        new(
            [.. knowledge.Directories.Select(directory => fullPathOf(directory, "directory of the documentation"))],
            knowledge.MemoryFile is { } memory ? fullPathOf(memory, "memory file") : null);

    // The service and its client can have different current directories, so a path is given in full.
    private static string fullPathOf(string path, string what)
    {
        try
        {
            return Path.IsPathFullyQualified(path)
                ? Path.GetFullPath(path)
                : throw new ProtocolException(StatusCodes.Status400BadRequest, $"The {what} '{path}' is not given as a full path on the machine of the service.");
        }
        catch (Exception exception) when (exception is ArgumentException or IOException)
        {
            // The path holds the character NUL or is too long, or null stands for it in a list, which the reading of the JSON lets through.
            throw new ProtocolException(StatusCodes.Status400BadRequest, $"No file and no directory can have the path that is given for the {what}.");
        }
    }

    private static long numberOf(StringValues value) =>
        value.Count == 0
            ? 0
            : long.TryParse(value.ToString(), NumberStyles.None, CultureInfo.InvariantCulture, out var number)
                ? number
                : throw new ProtocolException(StatusCodes.Status400BadRequest, "The number of an event is a whole number from 0.");

    private static async Task<T> readAsync<T>(HttpContext context)
        where T : class
    {
        try
        {
            return await JsonSerializer.DeserializeAsync<T>(context.Request.Body, ServiceProtocol.Json, context.RequestAborted)
                ?? throw new ProtocolException(StatusCodes.Status400BadRequest, "The body of the request is empty.");
        }
        catch (JsonException exception)
        {
            throw new ProtocolException(StatusCodes.Status400BadRequest, $"The body of the request cannot be read. {exception.Message}");
        }
    }

    private static Task writeAsync<T>(HttpContext context, int status, T body)
    {
        context.Response.StatusCode = status;

        return context.Response.WriteAsJsonAsync(body, ServiceProtocol.Json, context.RequestAborted);
    }

    private static Task writeErrorAsync(HttpContext context, int status, string message) => writeAsync(context, status, new ErrorInfo(message));
}
