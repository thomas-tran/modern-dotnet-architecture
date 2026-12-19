namespace ServiceMind.Requests.Domain;

internal enum ReuseVerdict { Allowed, Unavailable, Limited }

/// <summary>
/// Whether a requester may reuse an existing development database instead of receiving a separate one. Reuse is off
/// unless the host names the requesters who may reuse one and the longest duration they may keep it.
/// </summary>
internal sealed record DatabaseReusePolicy(IReadOnlySet<string> Requesters, int MaximumDays)
{
    public static ReuseVerdict Check(DatabaseReusePolicy? policy, string requester, int days, bool reuse)
    {
        if (!reuse)
            return ReuseVerdict.Allowed;
        if (policy is null)
            return ReuseVerdict.Unavailable;
        return policy.Requesters.Contains(requester) && days <= policy.MaximumDays
            ? ReuseVerdict.Allowed
            : ReuseVerdict.Limited;
    }
}
