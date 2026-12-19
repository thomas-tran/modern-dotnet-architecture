using ServiceMind.Requests.Domain;
using Sinew.Messaging;

namespace ServiceMind.Requests.Persistence;

/// <summary>The decision D4 and allocation identity O7 that approval saves, with the reviewed revision and time.</summary>
internal sealed record Decision(
    string Tenant,
    string RequestId,
    int Revision,
    string DecisionId,
    string ReviewerId,
    string OperationId,
    DateTimeOffset DecidedAt);

/// <summary>A challenge for training evidence, bound to the requester and the case revision it was issued for.</summary>
internal sealed record EvidenceChallenge(
    string Tenant,
    string RequestId,
    string Nonce,
    int Revision,
    string Requester,
    DateTimeOffset ExpiresAt);

/// <summary>Accepted training evidence for one case revision: who it proves, where it came from and until when.</summary>
internal sealed record EvidenceReceipt(
    string Tenant,
    string RequestId,
    int Revision,
    string Subject,
    string Source,
    DateTimeOffset AcceptedAt,
    DateTimeOffset ExpiresAt);

/// <summary>Facts about a case that live beside it: current training evidence and an agent's current read grant.</summary>
internal sealed record CaseStatus(bool TrainingCurrent, bool Delegated);

/// <summary>
/// A provider outcome Requests recorded for one task operation, accepted or not. <see cref="ReleaseKey"/> is set once
/// Requests has staged the release of the resource, so a release is asked for at most once.
/// </summary>
internal sealed record ResourceOutcomeRecord(
    string Tenant,
    string RequestId,
    int Revision,
    string OperationId,
    string Task,
    string Reference,
    bool Attributable,
    bool Accepted,
    string? Reason,
    string? ReleaseKey,
    DateTimeOffset RecordedAt);

/// <summary>A release Fulfilment confirmed for an operation, recorded for audit and operators.</summary>
internal sealed record ResourceReleaseRecord(
    string Tenant,
    string RequestId,
    string OperationId,
    string ReleaseKey,
    string Outcome,
    DateTimeOffset RecordedAt);

/// <summary>What Requests knows about a case's provider resources: the outcomes it recorded and the releases confirmed.</summary>
internal sealed record CaseResources(
    IReadOnlyList<ResourceOutcomeRecord> Outcomes,
    IReadOnlyList<ResourceReleaseRecord> Releases);

/// <summary>
/// The Requests persistence port. Each engine has one adapter with its own explicit SQL: SQLite for the reader labs and
/// PostgreSQL for the durable stack. Handlers decide; the adapter only reads facts and applies guarded writes.
/// </summary>
internal interface IRequestsStore
{
    /// <summary>Creates the tables if needed and records the reviewer grants. Safe to repeat.</summary>
    ValueTask InitialiseAsync(IReadOnlyCollection<RequestsReviewer> reviewers, CancellationToken ct);

    /// <summary>Reads a case and whether <paramref name="reader"/> holds a reviewer grant in <paramref name="tenant"/>.</summary>
    ValueTask<(RequestCase? Case, bool Assigned)> ReadAsync(string tenant, string id, string reader, CancellationToken ct);

    /// <summary>Begins one write transaction. Disposing it without <see cref="IRequestsUnitOfWork.CommitAsync"/> rolls back.</summary>
    ValueTask<IRequestsUnitOfWork> BeginAsync(CancellationToken ct);

    /// <summary>
    /// The unit of work for a consumed message. When <paramref name="delivery"/> is a store transaction of this engine,
    /// such as a Sinew consumer's on PostgreSQL, the unit of work joins it: its inbox record and the effect commit together,
    /// and <see cref="IRequestsUnitOfWork.CommitAsync"/> leaves the commit to the consumer host. Otherwise it begins one.
    /// </summary>
    ValueTask<IRequestsUnitOfWork> JoinAsync(IStoreTransaction? delivery, CancellationToken ct);

    /// <summary>The provider outcomes and confirmed releases recorded for a case, oldest first.</summary>
    ValueTask<CaseResources> ReadResourcesAsync(string tenant, string id, CancellationToken ct);

    /// <summary>Every case of <paramref name="tenant"/>, newest first. Handlers filter by visibility.</summary>
    ValueTask<IReadOnlyList<RequestCase>> ListAsync(string tenant, CancellationToken ct);

    /// <summary>Whether <paramref name="reviewer"/> holds a reviewer grant in <paramref name="tenant"/>.</summary>
    ValueTask<bool> IsReviewerAsync(string tenant, string reviewer, CancellationToken ct);

    /// <summary>
    /// Whether the requester has unexpired evidence for <paramref name="saved"/>'s current revision, and whether
    /// <paramref name="agent"/> holds an unrevoked, unexpired grant to read it.
    /// </summary>
    ValueTask<CaseStatus> ReadStatusAsync(RequestCase saved, string? agent, DateTimeOffset now, CancellationToken ct);

    /// <summary>Approved staff cases whose current revision has no unexpired training evidence yet.</summary>
    ValueTask<IReadOnlyList<RequestCase>> ListAwaitingTrainingAsync(DateTimeOffset now, CancellationToken ct);
}

/// <summary>
/// One business transaction. <see cref="Messages"/> is a Sinew store transaction over the same connection and
/// transaction, so a message staged through it commits or rolls back with the case.
/// </summary>
internal interface IRequestsUnitOfWork : IAsyncDisposable
{
    /// <summary>The transaction Sinew's <c>MessageStager</c> writes outbox rows into.</summary>
    IStoreTransaction Messages { get; }

    ValueTask<RequestCase?> FindAsync(string tenant, string id, CancellationToken ct);

    /// <summary>
    /// Whether <paramref name="reviewer"/> holds a grant in <paramref name="tenant"/>. PostgreSQL keeps a share lock on the
    /// grant row until commit, so the grant cannot be revoked between this check and the decision.
    /// </summary>
    ValueTask<bool> HoldReviewerGrantAsync(string tenant, string reviewer, CancellationToken ct);

    /// <summary>Inserts a new case at revision 0. False when the tenant already has a case with that ID.</summary>
    ValueTask<bool> TryCreateAsync(RequestCase created, CancellationToken ct);

    /// <summary>
    /// Saves the next revision with <paramref name="days"/> and the reuse term, only if the case is still open at
    /// <paramref name="expected"/>.
    /// </summary>
    ValueTask<bool> TryReviseTermsAsync(string tenant, string id, int expected, int days, bool reuse,
        CancellationToken ct);

    /// <summary>The conditional commit: moves the case to approved only if it is pending review at <paramref name="expected"/>.</summary>
    ValueTask<bool> TryApproveAsync(string tenant, string id, int expected, CancellationToken ct);

    ValueTask InsertDecisionAsync(Decision decision, CancellationToken ct);

    /// <summary>Cancels the case only if it is still at <paramref name="expected"/> and in <paramref name="seenState"/>.</summary>
    ValueTask<bool> TryCancelAsync(string tenant, string id, int expected, string seenState, CancellationToken ct);

    /// <summary>The unexpired receipt for this reviewer's retry key, if any.</summary>
    ValueTask<ApprovalReceipt?> FindReceiptAsync(string tenant, string reviewer, string retryKey, DateTimeOffset now,
        CancellationToken ct);

    /// <summary>Records a receipt. False when an unexpired receipt already holds the key.</summary>
    ValueTask<bool> TryRecordReceiptAsync(ApprovalReceipt receipt, CancellationToken ct);

    /// <summary>Grants or revokes <paramref name="agent"/>'s read of the case until <paramref name="expiresAt"/>.</summary>
    ValueTask SetDelegationAsync(RequestCase saved, string agent, DateTimeOffset expiresAt, bool revoked,
        CancellationToken ct);

    ValueTask InsertChallengeAsync(EvidenceChallenge challenge, CancellationToken ct);

    /// <summary>The unconsumed, unexpired challenge with this nonce for the requester and revision, if any.</summary>
    ValueTask<EvidenceChallenge?> FindChallengeAsync(RequestCase saved, string nonce, DateTimeOffset now,
        CancellationToken ct);

    /// <summary>Consumes the challenge. False when it was already consumed or has expired.</summary>
    ValueTask<bool> TryConsumeChallengeAsync(string tenant, string nonce, DateTimeOffset now, CancellationToken ct);

    /// <summary>Records the receipt, replacing earlier evidence for the same case revision.</summary>
    ValueTask RecordEvidenceAsync(EvidenceReceipt receipt, CancellationToken ct);

    /// <summary>
    /// Reads the case and holds it until commit. PostgreSQL locks the case row, so two outcomes of one case, or an
    /// outcome and a cancellation, are decided one after the other and each sees what the other committed.
    /// </summary>
    ValueTask<RequestCase?> LockAsync(string tenant, string id, CancellationToken ct);

    /// <summary>Whether the requester holds unexpired evidence for the case's current revision at <paramref name="now"/>.</summary>
    ValueTask<bool> HasCurrentTrainingAsync(RequestCase saved, DateTimeOffset now, CancellationToken ct);

    /// <summary>Moves the case from <paramref name="from"/> to <paramref name="to"/>, only if it is still there at <paramref name="expected"/>.</summary>
    ValueTask<bool> TryMoveAsync(string tenant, string id, int expected, string from, string to, CancellationToken ct);

    /// <summary>The outcome recorded for <paramref name="operation"/>, if any.</summary>
    ValueTask<ResourceOutcomeRecord?> FindOutcomeAsync(string tenant, string operation, CancellationToken ct);

    /// <summary>Every outcome recorded for the case, oldest first.</summary>
    ValueTask<IReadOnlyList<ResourceOutcomeRecord>> ListOutcomesAsync(string tenant, string id, CancellationToken ct);

    /// <summary>Records an outcome. False when one is already recorded for the operation.</summary>
    ValueTask<bool> TryRecordOutcomeAsync(ResourceOutcomeRecord outcome, CancellationToken ct);

    /// <summary>Notes that the operation's release was staged under <paramref name="releaseKey"/>. False if already noted.</summary>
    ValueTask<bool> TryMarkReleaseAsync(string tenant, string operation, string releaseKey, CancellationToken ct);

    /// <summary>Records a confirmed release. False when it is already recorded for the operation.</summary>
    ValueTask<bool> TryRecordReleaseAsync(ResourceReleaseRecord release, CancellationToken ct);

    ValueTask CommitAsync(CancellationToken ct);
}
