using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using MTPR.Agent.Core.Exceptions;
using MTPR.Agent.Core.Models;
using MTPR.Agent.Evaluation.Providers;

namespace MTPR.Agent.Evaluation.Verification;

/// <summary>
/// Compares a provider of the agent with its real service. A request without a key costs nothing and shows that the address is the address
/// of the service and how the service refuses; a request with a key shows the answer, its finish reason and the usage that the service reports.
/// </summary>
/// <param name="provider">The name of the provider.</param>
/// <param name="address">The address of the service.</param>
/// <param name="timeout">How long the service has for an answer.</param>
/// <param name="output">Receives what the probe found.</param>
/// <param name="transport">Creates what sends the requests; the network when omitted.</param>
internal sealed class ProviderProbe(string provider, Uri address, TimeSpan timeout, TextWriter output, Func<HttpMessageHandler>? transport = null)
{
    private const string question = "Reply with the word ok.";
    private const int answerTokens = 5;
    private const int longestText = 600;

    // A service that needs a key answers a request without one as not authorized, or as forbidden.
    private static readonly int[] refusals = [401, 403];

    /// <summary>
    /// Sends a request without a key and, when a key is given, a request with it.
    /// </summary>
    /// <param name="model">The model that the requests name.</param>
    /// <param name="key">The key of the service; <see langword="null"/> to send only the request without a key.</param>
    /// <param name="cancellationToken">Cancels the probe.</param>
    /// <returns>Whether the service answered every request as the provider expects.</returns>
    /// <exception cref="EvaluationException">No provider has the name.</exception>
    public async Task<bool> RunAsync(string model, string? key, CancellationToken cancellationToken)
    {
        output.WriteLine($"Provider '{provider}' at {address}");

        var verified = await callAsync(model, key: null, cancellationToken);

        if (key is not null)
        {
            verified &= await callAsync(model, key, cancellationToken);
        }

        output.WriteLine(verified
            ? "The service answers as the provider expects."
            : "The service does not answer as the provider expects.");

        return verified;
    }

    private async Task<bool> callAsync(string model, string? key, CancellationToken cancellationToken)
    {
        using ExchangeCapture capture = new(transport?.Invoke() ?? new SocketsHttpHandler());
        using HttpClient http = new(capture) { BaseAddress = address, Timeout = timeout };
        var languageModel = ProviderCatalog.Create(provider, http, key ?? string.Empty);
        LanguageModelRequest request = new(model, [new(ChatRole.User, question)], MaxOutputTokens: answerTokens);
        var started = Stopwatch.GetTimestamp();

        try
        {
            var response = await languageModel.CompleteAsync(request, cancellationToken);
            var usage = response.Usage is { } reported ? $"{reported.PromptTokens} + {reported.CompletionTokens} tokens" : "no usage reported";

            report(capture, key, string.Create(
                CultureInfo.InvariantCulture,
                $"Answer after {Stopwatch.GetElapsedTime(started).TotalSeconds:0.0} s: '{Texts.Shorten(response.Content, longestText)}', finish reason {response.FinishReason}, {usage}."));

            // A local server needs no key, so an answer to a request without one is in order as well.
            return true;
        }
        catch (LanguageModelException exception) when (exception.StatusCode is { } status)
        {
            var wait = exception.RetryAfter is { } after ? string.Create(CultureInfo.InvariantCulture, $", asks to wait {after.TotalSeconds:0.###} s") : string.Empty;

            report(capture, key, $"Status {status}{wait}, {describe(capture)}");

            return key is null && refusals.Contains(status);
        }
        catch (LanguageModelException exception)
        {
            report(capture, key, $"No usable answer: {exception.Message} {exception.InnerException?.Message}".TrimEnd());
        }
        catch (JsonException exception)
        {
            report(capture, key, $"The answer cannot be read as an answer of the provider: {exception.Message} It is {describe(capture)}");
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            report(capture, key, string.Create(CultureInfo.InvariantCulture, $"No answer within {timeout.TotalSeconds:0.###} second(s)."));
        }

        return false;
    }

    /// <returns>What the service sent: the kind of its content, and the beginning of it.</returns>
    private static string describe(ExchangeCapture capture)
    {
        var kind = capture.MediaType.Length == 0 ? "content without a type" : capture.MediaType;

        return $"{kind}: {Texts.Shorten(capture.Body, longestText)}";
    }

    private void report(ExchangeCapture capture, string? key, string finding)
    {
        output.WriteLine($"Request {(key is null ? "without a key" : "with the key")}: {capture.Request}");
        output.WriteLine($"  {finding}");
    }
}
