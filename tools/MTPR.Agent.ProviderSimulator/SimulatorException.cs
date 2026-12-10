namespace MTPR.Agent.ProviderSimulator;

/// <summary>
/// Raised when the simulator cannot do what it was asked for. The message says what the caller can change.
/// </summary>
public sealed class SimulatorException : Exception
{
    /// <summary>
    /// Initializes a new instance.
    /// </summary>
    /// <param name="problem">The kind of the problem.</param>
    /// <param name="message">What went wrong, and what the caller can change.</param>
    public SimulatorException(SimulatorProblem problem, string message)
        : base(message)
    {
        Problem = problem;
    }

    /// <summary>
    /// Initializes a new instance that wraps another exception.
    /// </summary>
    /// <param name="problem">The kind of the problem.</param>
    /// <param name="message">What went wrong, and what the caller can change.</param>
    /// <param name="innerException">The exception that caused the problem.</param>
    public SimulatorException(SimulatorProblem problem, string message, Exception innerException)
        : base(message, innerException)
    {
        Problem = problem;
    }

    /// <summary>
    /// Gets the kind of the problem.
    /// </summary>
    public SimulatorProblem Problem { get; }
}
