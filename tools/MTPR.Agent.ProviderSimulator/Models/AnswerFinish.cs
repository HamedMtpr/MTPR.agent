namespace MTPR.Agent.ProviderSimulator.Models;

/// <summary>
/// Why the text of an answer ends. Every protocol reports it under its own name.
/// </summary>
public enum AnswerFinish
{
    /// <summary>
    /// The model finished its answer.
    /// </summary>
    Stop,

    /// <summary>
    /// The answer reached the limit of its tokens and was cut off.
    /// </summary>
    Length,

    /// <summary>
    /// The provider withheld the answer because of its content.
    /// </summary>
    Filter,
}
