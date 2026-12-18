using System.Text.Json;
using MTPR.Agent.ProviderSimulator.Models;

namespace MTPR.Agent.ProviderSimulator.Recordings;

/// <summary>
/// The exchanges of a run as text: the form in which a run leaves the store, is kept under version control, and comes back.
/// Every request is written as what it adds to an earlier one, so a long conversation is written once.
/// </summary>
public sealed record Recording
{
    /// <summary>
    /// The name of the format, by which a file is recognized.
    /// </summary>
    public const string FormatName = "mtpr-provider-simulator-recording";

    /// <summary>
    /// The version of the format that this simulator reads and writes.
    /// </summary>
    public const int FormatVersion = 1;

    /// <summary>
    /// Gets the name of the format.
    /// </summary>
    public string Format { get; init; } = FormatName;

    /// <summary>
    /// Gets the version of the format.
    /// </summary>
    public int Version { get; init; } = FormatVersion;

    /// <summary>
    /// Gets the name of the run that was recorded.
    /// </summary>
    public string? Run { get; init; }

    /// <summary>
    /// Gets the exchanges in the order of their requests.
    /// </summary>
    public IReadOnlyList<RecordedExchange> Exchanges { get; init; } = [];

    /// <summary>
    /// Gets the form of the tool calls of the recorded run: <c>native</c> when a request offered tools in the native form of its protocol, or when
    /// the result of a call is a message of its own, and <c>text</c> otherwise. A run that offered tools is native also when it ended before the
    /// first result went back. A script holds answers without requests, which fit either form, so it has none.
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public string? ToolCalls =>
        Exchanges.All(exchange => exchange.Added.Count == 0)
            ? null
            : Exchanges.Any(exchange => exchange.OfferedTools || exchange.Added.Any(message => message.Role == ConversationMessage.Tool)) ? "native" : "text";

    /// <summary>
    /// Creates a script: a recording that holds only answers. It answers the requests of a run in their order, whatever they ask.
    /// </summary>
    /// <param name="answers">The answers in the order of the requests.</param>
    /// <returns>The recording.</returns>
    public static Recording OfAnswers(params SimulatedAnswer[] answers) =>
        new() { Exchanges = [.. answers.Select(answer => new RecordedExchange { Answer = answer })] };

    /// <summary>
    /// Reads a recording from its text.
    /// </summary>
    /// <param name="json">The text of the recording.</param>
    /// <returns>The recording.</returns>
    /// <exception cref="SimulatorException">The text is not a recording that this simulator reads.</exception>
    public static Recording Parse(string json)
    {
        Recording? recording;

        try
        {
            recording = JsonSerializer.Deserialize<Recording>(json, SimulatorJson.Compact);
        }
        catch (JsonException exception)
        {
            throw new SimulatorException(SimulatorProblem.Invalid, $"The recording cannot be read: {exception.Message}", exception);
        }

        if (recording?.problem() is { } problem)
        {
            throw new SimulatorException(SimulatorProblem.Invalid, $"The recording cannot be used: {problem}");
        }

        return recording ?? throw new SimulatorException(SimulatorProblem.Invalid, "The recording is empty.");
    }

    /// <summary>
    /// Reads a recording from a file.
    /// </summary>
    /// <param name="path">The path of the file.</param>
    /// <returns>The recording.</returns>
    /// <exception cref="SimulatorException">The file is not a recording that this simulator reads.</exception>
    public static Recording Load(string path) => Parse(File.ReadAllText(path));

    /// <summary>
    /// Writes the recording as text that a person can read and that a version control system can compare.
    /// </summary>
    /// <returns>The text, which ends with a line end.</returns>
    public string ToJson() => JsonSerializer.Serialize(this, SimulatorJson.Readable) + "\n";

    /// <summary>
    /// Writes the recording to a file.
    /// </summary>
    /// <param name="path">The path of the file.</param>
    public void Save(string path) => File.WriteAllText(path, ToJson());

    private string? problem()
    {
        if (Format != FormatName)
        {
            return $"its format is '{Format}', and a recording of the provider simulator has the format '{FormatName}'.";
        }

        if (Version != FormatVersion)
        {
            return $"it has the version {Version}, and this simulator reads the version {FormatVersion}.";
        }

        return Exchanges.Select(problemOf).FirstOrDefault(found => found is not null);
    }

    private static string? problemOf(RecordedExchange? exchange, int index)
    {
        var position = index + 1;

        if (exchange?.Answer is null)
        {
            return $"exchange {position} has no answer.";
        }

        if (exchange.Answer.Problem() is { } problem)
        {
            return $"the answer of exchange {position} cannot be delivered. {problem}";
        }

        if (exchange.Extends is < 1 || exchange.Extends >= position)
        {
            return $"exchange {position} extends exchange {exchange.Extends}, which does not come before it.";
        }

        if (exchange.Added.Any(message => message is null || !ConversationMessage.Roles.Contains(message.Role)))
        {
            return $"exchange {position} has a message without one of the roles '{string.Join("', '", ConversationMessage.Roles)}'.";
        }

        return null;
    }
}
