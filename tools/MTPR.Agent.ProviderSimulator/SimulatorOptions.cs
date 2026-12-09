using MTPR.Agent.ProviderSimulator.Recordings;

namespace MTPR.Agent.ProviderSimulator;

/// <summary>
/// The settings of a simulator.
/// </summary>
public sealed record SimulatorOptions
{
    /// <summary>
    /// The port that the simulator listens on when none is named.
    /// </summary>
    public const int DefaultPort = 8113;

    /// <summary>
    /// The number of characters of one chunk of a streamed answer when none is named.
    /// </summary>
    public const int DefaultStreamChunkCharacters = 40;

    /// <summary>
    /// Gets how long a call waits for a responder when no time is named.
    /// </summary>
    public static readonly TimeSpan DefaultAnswerWait = TimeSpan.FromMinutes(10);

    /// <summary>
    /// Gets the longest time that a call can wait for a responder.
    /// </summary>
    public static readonly TimeSpan LongestAnswerWait = TimeSpan.FromDays(1);

    /// <summary>
    /// Gets the path of the database when none is named: a file in the application data of the user, outside of every workspace.
    /// </summary>
    public static string DefaultDatabasePath =>
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.DoNotVerify),
            "MTPR.Agent",
            "ProviderSimulator",
            "simulator.db");

    /// <summary>
    /// Gets the port on the local machine that the simulator listens on. With 0 the system picks a free port.
    /// </summary>
    public int Port { get; init; } = DefaultPort;

    /// <summary>
    /// Gets the path of the database file. It belongs outside of the workspace of the agent, which would otherwise read and change it.
    /// </summary>
    public string DatabasePath { get; init; } = DefaultDatabasePath;

    /// <summary>
    /// Gets the name of the run that requests are recorded in; a name with the time of the start when omitted.
    /// </summary>
    public string? RunName { get; init; }

    /// <summary>
    /// Gets the recording that supplies the answers. Without one, a responder answers.
    /// </summary>
    public Recording? Replay { get; init; }

    /// <summary>
    /// Gets a value indicating whether a request that departs from the recording is refused. Otherwise it gets the recorded answer, and the departure is noted.
    /// </summary>
    public bool Strict { get; init; }

    /// <summary>
    /// Gets how long a call waits for a responder before the simulator answers that nobody answered, at most a day.
    /// The provider of the agent has to be as patient: the timeout of its HTTP client is what ends a call earlier.
    /// </summary>
    public TimeSpan AnswerWait { get; init; } = DefaultAnswerWait;

    /// <summary>
    /// Gets the number of tokens that a request may have. A longer request is refused as a model with that context refuses it. Without a limit no request is too long.
    /// </summary>
    public int? ContextTokens { get; init; }

    /// <summary>
    /// Gets the number of characters of one chunk of a streamed answer.
    /// </summary>
    public int StreamChunkCharacters { get; init; } = DefaultStreamChunkCharacters;

    /// <summary>
    /// Gets the pause between two chunks of a streamed answer.
    /// </summary>
    public TimeSpan StreamDelay { get; init; }

    /// <summary>
    /// Gets the clock that dates the exchanges and measures the waits.
    /// </summary>
    public TimeProvider TimeProvider { get; init; } = TimeProvider.System;

    /// <summary>
    /// Gets where the simulator writes what it does, one line for every event.
    /// </summary>
    public TextWriter Output { get; init; } = TextWriter.Null;

    /// <summary>
    /// Checks the settings.
    /// </summary>
    /// <exception cref="SimulatorException">A setting cannot be used.</exception>
    internal void Validate()
    {
        (bool Wrong, string Message)[] checks =
        [
            (Port is < 0 or > 65535, "The port is a number from 0 to 65535."),
            (string.IsNullOrWhiteSpace(DatabasePath), "The path of the database is missing."),
            (AnswerWait <= TimeSpan.Zero || AnswerWait > LongestAnswerWait, "The wait for an answer is longer than zero and at most a day."),
            (ContextTokens < 1, "The context of the model has at least one token."),
            (StreamChunkCharacters < 1, "A chunk of a stream has at least one character."),
            (StreamDelay < TimeSpan.Zero, "The pause between two chunks cannot be negative."),
        ];

        if (checks.FirstOrDefault(check => check.Wrong).Message is { } problem)
        {
            throw new SimulatorException(SimulatorProblem.Invalid, problem);
        }
    }
}
