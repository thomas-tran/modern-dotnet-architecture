namespace ServiceMind.Requests.Domain;

/// <summary>The states a case moves through. Only pending-review can be approved.</summary>
internal static class CaseStates
{
    public const string AwaitingTerms = "awaiting-terms";
    public const string PendingReview = "pending-review";
    public const string Approved = "approved";
    public const string Cancelled = "cancelled";
}

/// <summary>
/// One saved case as Requests knows it: its tenant scope, its requester, the ticket text, the current review revision
/// with its accepted duration, and the decision and operation once approved.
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
    string? OperationId)
{
    /// <summary>The facts approval needs, in the shape <see cref="ApprovalPolicy"/> takes.</summary>
    public Review Review => new(Tenant, Requester, Revision, State == CaseStates.PendingReview);
}
