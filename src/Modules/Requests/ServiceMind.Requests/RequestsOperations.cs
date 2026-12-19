using ServiceMind.Requests.Domain;
using ServiceMind.Requests.Features;
using ServiceMind.Requests.Persistence;
using Sinew;

namespace ServiceMind.Requests;

/// <summary>A duration an intake analysis suggested for a ticket, its source and its explanation.</summary>
public sealed record RequestCandidate(int? Days, string Source, string Explanation);

/// <summary>A case as a host composes it into its own views, with the facts that live beside it.</summary>
public sealed record RequestSnapshot(
    string Tenant,
    string Id,
    string Requester,
    string Ticket,
    string State,
    int Revision,
    int? Days,
    bool ReuseDatabase,
    string? DecisionId,
    string? OperationId,
    DateTimeOffset? DecidedAt,
    string? AssignedReviewer,
    bool Contractor,
    RequestCandidate? Candidate,
    bool TrainingCurrent,
    bool AgentGrant);

/// <summary>
/// A provider outcome as Requests recorded it, for operators: whether it was accepted, why not, the release Requests
/// asked for and whether Fulfilment confirmed it.
/// </summary>
public sealed record RequestResourceOutcome(
    string OperationId,
    string Task,
    string Reference,
    bool Attributable,
    bool Accepted,
    string? Reason,
    string? ReleaseKey,
    bool Released);

/// <summary>An open evidence challenge: the nonce to answer, the revision it is bound to and when it expires.</summary>
public sealed record RequestChallenge(string Nonce, int Revision, DateTimeOffset ExpiresAt);

/// <summary>Recorded evidence: the case revision it applies to, the course, the disclosed claims and its expiry.</summary>
public sealed record RequestEvidence(string Id, int Revision, string Course, IReadOnlyList<string> Disclosed,
    DateTimeOffset ExpiresAt);

/// <summary>
/// The result of a Requests operation for a host: an HTTP-style status, the stable reason code of a refusal with its
/// explanation, and the payload of a success.
/// </summary>
public sealed record RequestsReply(int Status, string? Reason = null)
{
    public bool Succeeded => Status is >= 200 and < 300;

    public string? Detail => Reason is null ? null : RequestsEndpoints.Describe(Reason);

    public RequestSnapshot? Case { get; init; }

    public IReadOnlyList<RequestSnapshot> Cases { get; init; } = [];

    public RequestChallenge? Challenge { get; init; }

    public RequestEvidence? Evidence { get; init; }

    public TimeSpan? DelegationLifetime { get; init; }
}

/// <summary>
/// The Requests operations a host composes into its own HTTP surface, such as the onboarding demo's plan routes. Each
/// call dispatches the module's command or query through Sinew, so the declared caller kinds and policies apply exactly
/// as they do for <see cref="RequestsModule.MapRequestsEndpoints"/>. The caller is the one the host set on
/// <see cref="ICallerContextAccessor"/>.
/// </summary>
public sealed class RequestsOperations
{
    private readonly IDispatcher dispatcher;
    private readonly IRequestsStore store;
    private readonly ICallerContextAccessor callers;
    private readonly TimeProvider time;

    internal RequestsOperations(IDispatcher dispatcher, IRequestsStore store, ICallerContextAccessor callers,
        TimeProvider time)
    {
        this.dispatcher = dispatcher;
        this.store = store;
        this.callers = callers;
        this.time = time;
    }

    public async Task<RequestsReply> SubmitAsync(string? id, string? ticket, RequestCandidate? candidate,
        CancellationToken ct) =>
        await ReplyAsync(await dispatcher.TrySendAsync(new SubmitRequest(id, ticket,
            candidate is null ? null : new CaseCandidate(candidate.Days, candidate.Source, candidate.Explanation)), ct),
            null, ct);

    /// <summary>
    /// Reads a case as the current caller may see it. A user reads through the visibility rules; an agent reads only
    /// the case it acts for under a current grant. <paramref name="agent"/> names the agent whose grant the snapshot
    /// reports.
    /// </summary>
    public async Task<RequestsReply> ReadAsync(string id, string? agent, CancellationToken ct) =>
        callers.Current.Kind == CallerKind.Agent
            ? await ReplyAsync(await dispatcher.TrySendAsync(new ReadDelegated(id), ct), agent, ct)
            : await ReplyAsync(await dispatcher.TrySendAsync(new ReadRequest(id), ct), agent, ct);

    public async Task<RequestsReply> ListAsync(string? agent, CancellationToken ct) =>
        await ReplyAsync(await dispatcher.TrySendAsync(new ListRequests(), ct), agent, ct);

    public async Task<RequestsReply> ConfirmTermsAsync(string id, int expectedRevision, int days, bool reuseDatabase,
        CancellationToken ct) =>
        await ReplyAsync(await dispatcher.TrySendAsync(new ConfirmTerms(id, expectedRevision, days, reuseDatabase), ct),
            null, ct);

    public async Task<RequestsReply> ApproveAsync(string id, int expectedRevision, string? retryKey,
        CancellationToken ct) =>
        await ReplyAsync(await dispatcher.TrySendAsync(new ApproveRequest(id, expectedRevision, retryKey), ct), null, ct);

    public async Task<RequestsReply> CancelAsync(string id, int expectedRevision, CancellationToken ct) =>
        await ReplyAsync(await dispatcher.TrySendAsync(new CancelRequest(id, expectedRevision), ct), null, ct);

    public async Task<RequestsReply> SetDelegationAsync(string id, string agent, bool enabled, CancellationToken ct) =>
        await ReplyAsync(await dispatcher.TrySendAsync(new SetDelegation(id, agent, enabled), ct), null, ct);

    public async Task<RequestsReply> CreateChallengeAsync(string id, CancellationToken ct) =>
        await ReplyAsync(await dispatcher.TrySendAsync(new CreateEvidenceChallenge(id), ct), null, ct, created: true);

    public async Task<RequestsReply> FindChallengeAsync(string id, string? nonce, CancellationToken ct) =>
        await ReplyAsync(await dispatcher.TrySendAsync(new FindEvidenceChallenge(id, nonce), ct), null, ct);

    public async Task<RequestsReply> AcceptEvidenceAsync(string id, string? nonce, string? presentation,
        CancellationToken ct) =>
        await ReplyAsync(await dispatcher.TrySendAsync(new AcceptEvidence(id, nonce, presentation), ct), null, ct);

    /// <summary>
    /// The provider outcomes Requests recorded for a case, for an operator of its tenant. Anyone else gets an empty list.
    /// </summary>
    public async Task<IReadOnlyList<RequestResourceOutcome>> ReadResourceOutcomesAsync(string id, CancellationToken ct)
    {
        if (!RequestRoles.IsOperator(callers.Current) || callers.Current.Tenant is not { } tenant)
            return [];
        var resources = await store.ReadResourcesAsync(tenant, id, ct);
        var released = resources.Releases.Select(item => item.OperationId).ToHashSet(StringComparer.Ordinal);
        return
        [
            .. resources.Outcomes.Select(item => new RequestResourceOutcome(item.OperationId, item.Task, item.Reference,
                item.Attributable, item.Accepted, item.Reason, item.ReleaseKey, released.Contains(item.OperationId)))
        ];
    }

    public async Task<RequestsReply> RecordTrainingAsync(string id, CancellationToken ct) =>
        await ReplyAsync(await dispatcher.TrySendAsync(new RecordTrainingCompletion(id), ct), null, ct);

    private async Task<RequestsReply> ReplyAsync(DispatchResult<RequestOutcome> result, string? agent,
        CancellationToken ct, bool created = false)
    {
        if (!result.IsSuccess)
        {
            var problem = result.Problem!;
            return problem.Kind == FailureKind.Error
                ? new RequestsReply(500, "unexpected-failure")
                : new RequestsReply(problem.Status, problem.Code);
        }

        return result.Value switch
        {
            RequestOutcome.Saved { Source: { } source } saved =>
                new RequestsReply(saved.Created ? 201 : 200) { Case = await SnapshotAsync(source, agent, ct) },
            RequestOutcome.Listed listed => new RequestsReply(200)
            {
                Cases = await Task.WhenAll(listed.Cases.Select(item => SnapshotAsync(item, agent, ct)))
            },
            RequestOutcome.Delegated delegated => new RequestsReply(200) { DelegationLifetime = delegated.Lifetime },
            RequestOutcome.Challenged challenged => new RequestsReply(created ? 201 : 200)
            {
                Challenge = new RequestChallenge(challenged.Challenge.Nonce, challenged.Challenge.Revision,
                    challenged.Challenge.ExpiresAt)
            },
            RequestOutcome.EvidenceRecorded evidence => new RequestsReply(200)
            {
                Evidence = new RequestEvidence(evidence.Id, evidence.Revision, evidence.Course, evidence.Disclosed,
                    evidence.ExpiresAt)
            },
            RequestOutcome.NotFound => new RequestsReply(404, RequestCodes.NotFound),
            RequestOutcome.Conflict conflict => new RequestsReply(409, conflict.Code),
            RequestOutcome.Forbidden forbidden => new RequestsReply(403, forbidden.Code),
            RequestOutcome.Invalid invalid => new RequestsReply(400, invalid.Code),
            RequestOutcome.Unprocessable refused => new RequestsReply(422, refused.Code),
            _ => new RequestsReply(500, "unexpected-failure")
        };
    }

    private async Task<RequestSnapshot> SnapshotAsync(RequestCase saved, string? agent, CancellationToken ct)
    {
        var status = await store.ReadStatusAsync(saved, agent, time.GetUtcNow(), ct);
        return new RequestSnapshot(saved.Tenant, saved.Id, saved.Requester, saved.Ticket, saved.State, saved.Revision,
            saved.Days, saved.ReuseDatabase, saved.DecisionId, saved.OperationId, saved.DecidedAt,
            saved.AssignedReviewer, saved.Contractor,
            saved.Candidate is { } candidate
                ? new RequestCandidate(candidate.Days, candidate.Source, candidate.Explanation)
                : null,
            status.TrainingCurrent, status.Delegated);
    }
}
