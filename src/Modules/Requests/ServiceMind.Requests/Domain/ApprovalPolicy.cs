namespace ServiceMind.Requests.Domain;

/// <summary>
/// The review facts of one case: its tenant, its requester, its current revision, whether it awaits review and, when
/// intake named one, the reviewer it is assigned to.
/// </summary>
internal sealed record Review(string Tenant, string Owner, int Revision, bool Pending, string? AssignedReviewer = null);

/// <summary>The caller as approval sees them: tenant, stable identity, human or not, and a local reviewer grant.</summary>
internal sealed record Reviewer(string Tenant, string Id, bool Human, bool Assigned);

/// <summary>What approval may do. HTTP maps Hidden to 404, Forbidden to 403 and Refresh to 409.</summary>
internal enum Verdict { Allow, Hidden, Forbidden, Refresh }

/// <summary>
/// The Chapter 6 approval rules over trusted facts, with no I/O. Visibility comes first so a caller who cannot see the
/// case learns nothing about its revision. A missing case is hidden too, so the two are indistinguishable.
/// </summary>
internal static class ApprovalPolicy
{
    public static Verdict Decide(Reviewer reviewer, Review? request, int seen)
    {
        if (request is null || !CanSee(reviewer, request))
            return Verdict.Hidden;

        if (!reviewer.Human || reviewer.Id == request.Owner)
            return Verdict.Forbidden;

        if (!request.Pending || request.Revision != seen)
            return Verdict.Refresh;

        return Verdict.Allow;
    }

    /// <summary>
    /// The requester and an assigned reviewer of the same tenant may see a case. Nobody else may. A reviewer grant
    /// covers the tenant's cases, except a case assigned at intake to a named reviewer, which only that reviewer sees.
    /// </summary>
    public static bool CanSee(Reviewer reviewer, Review request) =>
        reviewer.Tenant == request.Tenant
        && (reviewer.Id == request.Owner
            || (reviewer.Assigned && (request.AssignedReviewer is null || request.AssignedReviewer == reviewer.Id)));
}
