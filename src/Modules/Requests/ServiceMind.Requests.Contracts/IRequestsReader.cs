namespace ServiceMind.Requests.Contracts;

/// <summary>
/// What another module may ask Requests before it acts on a case: whether the revision it holds is still the approved
/// one, the terms it was approved with, and whether the requester's training evidence for that revision is current.
/// </summary>
/// <param name="Approved">
/// The case is approved, or already ready, at exactly the asked revision. False once it is cancelled or blocked.
/// </param>
/// <param name="Requester">The requester, the subject of the work.</param>
/// <param name="Contractor">Whether the requester is a contractor, which widens the training the work requires.</param>
/// <param name="ReuseDatabase">Whether the approved terms reuse an existing development database.</param>
/// <param name="Days">The approved duration in days.</param>
/// <param name="TrainingCurrent">Whether unexpired training evidence exists for the asked revision.</param>
public sealed record RequestStartFacts(
    bool Approved,
    string Requester,
    bool Contractor,
    bool ReuseDatabase,
    int Days,
    bool TrainingCurrent);

/// <summary>
/// The in-process read Requests offers other modules. It is a trusted read for workloads such as the fulfilment worker;
/// caller visibility rules do not apply, so no module exposes its answers to an end user unchanged.
/// </summary>
public interface IRequestsReader
{
    /// <summary>The facts for <paramref name="requestId"/> at <paramref name="revision"/>, or null when no such case exists.</summary>
    ValueTask<RequestStartFacts?> CheckStartAsync(string tenant, string requestId, int revision, CancellationToken ct);
}
