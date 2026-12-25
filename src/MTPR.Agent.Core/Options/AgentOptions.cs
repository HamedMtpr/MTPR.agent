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
    /// The upper bound on the characters of a conversation of several messages whose options name none. Every call of the model sends
    /// the whole conversation, so one without a limit would cost more with every message.
    /// </summary>
    public const int DefaultMaxConversationCharacters = 100_000;

    /// <summary>
    /// The form of the tool calls of a run whose options name none.
    /// </summary>
    public const ToolCallForm DefaultToolCalls = ToolCallForm.Text;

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
    /// A conversation of several messages has the limit <see cref="DefaultMaxConversationCharacters"/> in that case.
    /// </summary>
    public int? MaxConversationCharacters { get; }

    /// <summary>
    /// Gets how the agent calls its tools: in its text protocol, in the native form of the provider, or natively with the text protocol
    /// for a service that refuses the tools.
    /// </summary>
    public ToolCallForm ToolCalls { get; }

    /// <summary>
    /// Gets whether the agent is offered <c>verify_change</c>, which builds, tests and reviews a change in one call. It is switched off by default,
    /// and an agent in the read-only mode is never offered it.
    /// </summary>
    public bool VerifyChange { get; }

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
    /// <param name="toolCalls">How the agent calls its tools.</param>
    /// <param name="verifyChange">Whether the agent is offered <c>verify_change</c>.</param>
    public AgentOptions(
        string model,
        int maxIterations = DefaultMaxIterations,
        int maxConsecutiveFailures = DefaultMaxConsecutiveFailures,
        double? temperature = null,
        int? maxOutputTokens = null,
        int? maxConversationCharacters = null,
        ToolCallForm toolCalls = DefaultToolCalls,
        bool verifyChange = false)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(model);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxIterations, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxConsecutiveFailures, 1);

        if (!Enum.IsDefined(toolCalls))
        {
            throw new ArgumentOutOfRangeException(nameof(toolCalls), toolCalls, "The form of the tool calls is not known.");
        }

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
        ToolCalls = toolCalls;
        VerifyChange = verifyChange;
    }

    /// <returns>These options for a conversation of several messages, which is never without a limit.</returns>
    internal AgentOptions ForConversation() =>
        MaxConversationCharacters is not null
            ? this
            : new(Model, MaxIterations, MaxConsecutiveFailures, Temperature, MaxOutputTokens, DefaultMaxConversationCharacters, ToolCalls, VerifyChange);
}
