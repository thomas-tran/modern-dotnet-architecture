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

    /// <summary>Saves the next revision with <paramref name="days"/>, only if the case is still open at <paramref name="expected"/>.</summary>
    ValueTask<bool> TryReviseTermsAsync(string tenant, string id, int expected, int days, CancellationToken ct);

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

    ValueTask CommitAsync(CancellationToken ct);
}
