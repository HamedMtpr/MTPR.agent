using System.Text.Json;
using MTPR.Agent.Core.Exceptions;

namespace MTPR.Agent.Core.Resilience;

/// <summary>
/// Tells the failures of a model call that can pass by themselves from the failures that will happen again.
/// </summary>
internal static class TransientFailure
{
    // A timeout, a request that came too early, too many requests, and the errors and the overload of a server.
    private static readonly int[] passingStatusCodes = [408, 425, 429, 500, 502, 503, 504, 529];

    /// <returns>
    /// <see langword="true"/> for a response with a status that reports a passing problem, and for a call that got no usable response at all:
    /// it was not sent, it did not finish in time, the connection broke, or the answer could not be read.
    /// </returns>
    public static bool IsTransient(Exception exception) =>
        exception switch
        {
            LanguageModelException { StatusCode: { } statusCode } => passingStatusCodes.Contains(statusCode),
            LanguageModelException or OperationCanceledException or HttpRequestException or IOException or JsonException => true,
            _ => false
        };
}
