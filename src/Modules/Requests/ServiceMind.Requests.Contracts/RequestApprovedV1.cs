using Sinew;

namespace ServiceMind.Requests.Contracts;

/// <summary>
/// E9: the fact that Requests committed a human decision about one revision. Published to
/// <see cref="RequestsDestinations.Approvals"/> for Notifications and Timeline. It is not an execution grant.
/// </summary>
/// <param name="RequestId">The case, for example R42.</param>
/// <param name="Revision">The approved review revision.</param>
/// <param name="DecisionId">D4: the decision record.</param>
/// <param name="DecidedAt">When the decision committed, in UTC.</param>
[Message("requests.request-approved", Version = 1)]
public sealed record RequestApprovedV1(string RequestId, int Revision, string DecisionId, DateTimeOffset DecidedAt) : IIntegrationEvent;
