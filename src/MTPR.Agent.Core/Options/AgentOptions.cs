namespace MTPR.Agent.Core.Options;

/// <summary>
/// Settings that control an agent run.
/// </summary>
public sealed class AgentOptions
{
    /// <summary>
    /// Default upper bound on loop iterations.
    /// </summary>
    public const int DefaultMaxIterations = 25;

    /// <summary>
    /// Default number of consecutive failed iterations that stops a run.
    /// </summary>
    public const int DefaultMaxConsecutiveFailures = 3;

    /// <summary>
    /// Gets the identifier of the model to use.
    /// </summary>
    public string Model { get; }

    /// <summary>
    /// Gets the upper bound on loop iterations.
    /// </summary>
    public int MaxIterations { get; }

    /// <summary>
    /// Gets the number of consecutive failed iterations that stops a run.
    /// </summary>
    public int MaxConsecutiveFailures { get; }

    /// <summary>
    /// Gets the optional sampling temperature.
    /// </summary>
    public double? Temperature { get; }

    /// <summary>
    /// Gets the optional upper bound on tokens generated per model call.
    /// </summary>
    public int? MaxOutputTokens { get; }

    /// <summary>
    /// Gets the optional upper bound on the characters of the instructions and the conversation that are sent to the model.
    /// When a long run exceeds it, the oldest long messages are shortened; <see langword="null"/> keeps every message in full.
    /// </summary>
    public int? MaxConversationCharacters { get; }

    /// <summary>
    /// Initializes the options.
    /// </summary>
    /// <param name="model">Identifier of the model to use.</param>
    /// <param name="maxIterations">Upper bound on loop iterations.</param>
    /// <param name="maxConsecutiveFailures">Number of consecutive failed iterations that stops a run.</param>
    /// <param name="temperature">Optional sampling temperature.</param>
    /// <param name="maxOutputTokens">Optional upper bound on tokens generated per model call.</param>
    /// <param name="maxConversationCharacters">
    /// Optional upper bound on the characters of the instructions and the conversation; older long messages are shortened when it is exceeded.
    /// </param>
    public AgentOptions(
        string model,
        int maxIterations = DefaultMaxIterations,
        int maxConsecutiveFailures = DefaultMaxConsecutiveFailures,
        double? temperature = null,
        int? maxOutputTokens = null,
        int? maxConversationCharacters = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(model);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxIterations, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxConsecutiveFailures, 1);

        if (maxConversationCharacters is not null)
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(maxConversationCharacters.Value, 1);
        }

        Model = model;
        MaxIterations = maxIterations;
        MaxConsecutiveFailures = maxConsecutiveFailures;
        Temperature = temperature;
        MaxOutputTokens = maxOutputTokens;
        MaxConversationCharacters = maxConversationCharacters;
    }
}
