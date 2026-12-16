namespace MTPR.Agent.Evaluation;

/// <summary>
/// Raised when the evaluation cannot do what it was asked for. The message says what the caller can change.
/// </summary>
public sealed class EvaluationException : Exception
{
    /// <summary>
    /// Initializes a new instance.
    /// </summary>
    /// <param name="message">What went wrong, and what the caller can change.</param>
    public EvaluationException(string message)
        : base(message)
    {
    }

    /// <summary>
    /// Initializes a new instance that wraps another exception.
    /// </summary>
    /// <param name="message">What went wrong, and what the caller can change.</param>
    /// <param name="innerException">The exception that caused the problem.</param>
    public EvaluationException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
