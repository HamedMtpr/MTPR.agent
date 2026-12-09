using System.Globalization;
using System.Text;
using Microsoft.AspNetCore.Http;
using MTPR.Agent.ProviderSimulator.Models;
using MTPR.Agent.ProviderSimulator.Protocols;

namespace MTPR.Agent.ProviderSimulator.Hosting;

/// <summary>
/// Sends an answer to the caller: complete or as a stream, and for a failure in the way that the failure asks for.
/// </summary>
internal sealed class AnswerWriter(SimulatorOptions options)
{
    private const string jsonContent = "application/json; charset=utf-8";
    private const string eventStream = "text/event-stream";
    private const string defaultFailureMessage = "The provider simulator was asked to fail this call.";

    // The beginning of an event whose data cannot be read.
    private const string unreadableFrame = "data: {\"unreadable\n\n";

    /// <summary>
    /// Sends what was decided for a call.
    /// </summary>
    public async Task WriteAsync(HttpContext context, ProviderProtocol protocol, ProviderCall call, Delivery delivery, CancellationToken cancellationToken)
    {
        var (_, answer, completion) = delivery;

        // A provider that is slow: the caller may give up in the meantime.
        await Task.Delay(TimeSpan.FromMilliseconds(answer.DelayMilliseconds), options.TimeProvider, cancellationToken);

        if (answer.Failure is not { } failure)
        {
            await (call.Streamed
                ? streamAsync(context, call, framesOf(protocol, call, completion, int.MaxValue).Concat(protocol.StreamEnd(call, completion)), cancellationToken)
                : writeAsync(context, StatusCodes.Status200OK, protocol.Complete(call, completion), cancellationToken));

            return;
        }

        switch (failure.Kind)
        {
            case FailureKind.Status:
                await WriteErrorAsync(
                    context,
                    protocol.Error(failure.Status!.Value, failure.Message ?? defaultFailureMessage, failure.RetryAfterSeconds),
                    cancellationToken);
                break;

            case FailureKind.TooLong:
                await WriteErrorAsync(
                    context,
                    protocol.TooLong(completion.PromptTokens, options.ContextTokens ?? completion.PromptTokens - 1),
                    cancellationToken);
                break;

            case FailureKind.Unreadable when call.Streamed:
                await streamAsync(context, call, protocol.StreamStart(call, completion).Append(unreadableFrame), cancellationToken);
                break;

            case FailureKind.Unreadable:
                // Half of an answer is not JSON any more.
                var body = protocol.Complete(call, completion);

                await writeAsync(context, StatusCodes.Status200OK, body[..(body.Length / 2)], cancellationToken);
                break;

            default:
                // The connection breaks: at once for a complete call, and after the first chunks for a stream.
                string[] delivered = call.Streamed ? [.. framesOf(protocol, call, completion, failure.AfterChunks ?? 1)] : [];

                if (delivered.Length == 0)
                {
                    context.Abort();
                    break;
                }

                // An aborted connection can take with it what was sent but not read yet. So the response announces one byte more
                // than it delivers: the caller reads every chunk, and then finds that the response ended too early.
                context.Response.ContentLength = delivered.Sum(Encoding.UTF8.GetByteCount) + 1;
                await streamAsync(context, call, delivered, cancellationToken);
                break;
        }
    }

    /// <summary>
    /// Sends an error in the format of a protocol.
    /// </summary>
    public static Task WriteErrorAsync(HttpContext context, ProtocolError error, CancellationToken cancellationToken)
    {
        if (error.RetryAfterSeconds is { } seconds)
        {
            context.Response.Headers.RetryAfter = seconds.ToString(CultureInfo.InvariantCulture);
        }

        return writeAsync(context, error.Status, error.Body, cancellationToken);
    }

    private IEnumerable<string> framesOf(ProviderProtocol protocol, ProviderCall call, Completion completion, int pieces) =>
        protocol.StreamStart(call, completion)
            .Concat(TextPieces.Split(completion.Text, options.StreamChunkCharacters)
                .Take(pieces)
                .Select(piece => protocol.StreamPiece(call, completion, piece)));

    private async Task streamAsync(HttpContext context, ProviderCall call, IEnumerable<string> frames, CancellationToken cancellationToken)
    {
        context.Response.StatusCode = StatusCodes.Status200OK;
        context.Response.ContentType = call.StreamedAsEvents ? eventStream : jsonContent;
        context.Response.Headers.CacheControl = "no-cache";

        foreach (var frame in frames)
        {
            await context.Response.WriteAsync(frame, cancellationToken);
            await context.Response.Body.FlushAsync(cancellationToken);
            await Task.Delay(options.StreamDelay, options.TimeProvider, cancellationToken);
        }
    }

    private static Task writeAsync(HttpContext context, int status, string body, CancellationToken cancellationToken)
    {
        context.Response.StatusCode = status;
        context.Response.ContentType = jsonContent;

        return context.Response.WriteAsync(body, cancellationToken);
    }
}
