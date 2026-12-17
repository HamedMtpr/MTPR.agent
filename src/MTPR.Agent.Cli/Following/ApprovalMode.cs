namespace MTPR.Agent.Cli.Following;

/// <summary>
/// How the console client answers the requests for approval of a run.
/// </summary>
internal enum ApprovalMode
{
    /// <summary>The client asks the user, who answers with y or n.</summary>
    Ask,

    /// <summary>The client approves every request.</summary>
    Yes,

    /// <summary>The client denies every request.</summary>
    No,
}
