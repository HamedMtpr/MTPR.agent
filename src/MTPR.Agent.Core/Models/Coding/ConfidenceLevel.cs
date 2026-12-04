namespace MTPR.Agent.Core.Models.Coding;

/// <summary>
/// Confidence level in a review issue detection.
/// </summary>
public enum ConfidenceLevel
{
    /// <summary>
    /// Low confidence; issue may be false positive.
    /// </summary>
    Low,

    /// <summary>
    /// Medium confidence; issue likely valid but needs verification.
    /// </summary>
    Medium,

    /// <summary>
    /// High confidence; issue is very likely valid.
    /// </summary>
    High,

    /// <summary>
    /// Verified; issue confirmed by multiple independent analyses.
    /// </summary>
    Verified
}
