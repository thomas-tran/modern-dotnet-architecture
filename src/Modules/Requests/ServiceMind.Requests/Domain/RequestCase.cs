namespace ServiceMind.Requests.Domain;

/// <summary>
/// The states a case moves through (Figure R.3). Only pending-review can be approved. An approved case becomes ready when
/// every required task has an accepted outcome, or blocked when training evidence expired before an outcome could be
/// accepted. Any state but cancelled can be cancelled.
/// </summary>
internal static class CaseStates
{
    public const string AwaitingTerms = "awaiting-terms";
    public const string PendingReview = "pending-review";
    public const string Approved = "approved";
    public const string Ready = "ready";
    public const string Blocked = "blocked";
    public const string Cancelled = "cancelled";
}

/// <summary>
/// The duration an intake analysis suggested for the ticket, where the suggestion came from and why. Advisory only:
/// the requester still confirms the terms.
/// </summary>
internal sealed record CaseCandidate(int? Days, string Source, string Explanation);

/// <summary>
/// One saved case as Requests knows it: its tenant scope, its requester, the ticket text, the current review revision
/// with its accepted duration and database-reuse term, and the decision and operation once approved. The reviewer the
/// case is assigned to, the requester's contractor status and the intake candidate are recorded at intake.
/// </summary>
internal sealed record RequestCase(
    string Tenant,
    string Id,
    string Requester,
    string Ticket,
    string State,
    int Revision,
    int? Days,
    string? DecisionId,
    string? OperationId,
    bool ReuseDatabase = false,
    DateTimeOffset? DecidedAt = null,
    string? AssignedReviewer = null,
    bool Contractor = false,
    CaseCandidate? Candidate = null)
{
    /// <summary>The facts approval needs, in the shape <see cref="ApprovalPolicy"/> takes.</summary>
    public Review Review => new(Tenant, Requester, Revision, State == CaseStates.PendingReview, AssignedReviewer);
}
