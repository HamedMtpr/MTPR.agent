namespace MTPR.Agent.Core.Models.Coding;

/// <summary>
/// Progress of a plan step.
/// </summary>
public enum PlanStepStatus
{
    /// <summary>The step has not started.</summary>
    Pending,

    /// <summary>The step is being worked on.</summary>
    InProgress,

    /// <summary>The step is finished.</summary>
    Done,
}
