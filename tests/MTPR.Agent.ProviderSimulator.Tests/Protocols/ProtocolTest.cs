using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Primitives;
using MTPR.Agent.ProviderSimulator.Models;
using MTPR.Agent.ProviderSimulator.Protocols;
using Mtpr.TestUtilities;

namespace MTPR.Agent.ProviderSimulator.Tests.Protocols;

/// <summary>
/// Base of the tests of a protocol: they hand the protocol a request as it arrives, and read what the protocol writes as a client reads it.
/// </summary>
public abstract class ProtocolTest : UnitTest
{
    private protected static readonly Completion Answered = new(7, "Hello, world!", AnswerFinish.Stop, PromptTokens: 12, CompletionTokens: 4, Created: 1_796_840_000);

    private protected static ProviderRequest RequestOf(
        ProviderProfile profile,
        string path,
        string body,
        string method = "POST",
        (string Name, string Value)[]? headers = null,
        (string Name, string Value)[]? query = null) =>
        new(
            profile,
            method,
            path,
            new HeaderDictionary((headers ?? []).ToDictionary(header => header.Name, header => new StringValues(header.Value), StringComparer.OrdinalIgnoreCase)),
            new QueryCollection((query ?? []).ToDictionary(parameter => parameter.Name, parameter => new StringValues(parameter.Value))),
            body);

    /// <returns>The data of the events of a stream, as a client reads them line by line.</returns>
    protected static List<JsonElement> DataOf(IEnumerable<string> frames) =>
    [
        .. string.Concat(frames)
            .Split('\n')
            .Where(line => line.StartsWith("data: {", StringComparison.Ordinal))
            .Select(line => JsonElement.Parse(line["data: ".Length..])),
    ];

    /// <returns>The names of the events of a stream.</returns>
    protected static List<string> EventsOf(IEnumerable<string> frames) =>
    [
        .. string.Concat(frames)
            .Split('\n')
            .Where(line => line.StartsWith("event: ", StringComparison.Ordinal))
            .Select(line => line["event: ".Length..]),
    ];
}
