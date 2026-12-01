namespace MTPR.Agent.Core.Models.Coding;

/// <summary>
/// One step of the plan the agent made for a task.
/// </summary>
/// <param name="Description">What the step does.</param>
/// <param name="Status">Progress of the step.</param>
public sealed record PlanStep(string Description, PlanStepStatus Status);
