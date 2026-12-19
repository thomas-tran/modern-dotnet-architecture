using ServiceMind.Fulfilment.Contracts;
using ServiceMind.Fulfilment.Domain;
using Sinew.Messaging;

namespace ServiceMind.Fulfilment.Persistence;

/// <summary>A release instruction as Fulfilment checks it: the task's operation, its reference and the release key.</summary>
internal sealed record ReleaseRequest(string Tenant, string RequestId, string Operation, string Reference,
    string ReleaseKey);

/// <summary>
/// The Fulfilment module's storage port, with one adapter per engine and explicit SQL in each. Every write that changes a
/// task checks the lease that authorised it, and every activity and resource outcome is recorded or staged in the
/// transaction that records its cause.
/// </summary>
internal interface IFulfilmentStore : IAsyncDisposable
{
    ValueTask InitialiseAsync(CancellationToken ct);

    /// <summary>The job and its tasks in catalogue order, or a null job when no instruction has arrived.</summary>
    ValueTask<(JobRecord? Job, IReadOnlyList<TaskRecord> Tasks)> ReadJobAsync(string tenant, string requestId,
        CancellationToken ct);

    /// <summary>
    /// Records an accepted instruction and creates its tasks, inside <paramref name="delivery"/> when the consumer runs in
    /// a store transaction of the same database. False when the job was already accepted.
    /// </summary>
    ValueTask<bool> AcceptAsync(JobRecord job, IReadOnlyList<TaskRecord> tasks, IStoreTransaction? delivery,
        CancellationToken ct);

    /// <summary>
    /// Applies a cancel instruction: cancels unstarted tasks and preserves shared ones, while tasks still with the
    /// provider keep the cancellation for their outcome. With no job yet it records the cancellation for the instruction
    /// that follows. False when already applied.
    /// </summary>
    ValueTask<bool> CancelAsync(JobRecord tombstone, IStoreTransaction? delivery, CancellationToken ct);

    /// <summary>
    /// Applies a release instruction under <see cref="TaskRules.OnRelease"/>: a ready resource this operation created
    /// becomes release-pending, inside <paramref name="delivery"/> when there is one. Returns what was decided.
    /// </summary>
    ValueTask<ReleaseVerdict> ReleaseAsync(ReleaseRequest release, DateTimeOffset now, IStoreTransaction? delivery,
        CancellationToken ct);

    /// <summary>The activities recorded for the request's tasks, newest first, at most 40.</summary>
    ValueTask<IReadOnlyList<FulfilmentActivity>> ReadActivityAsync(string tenant, string requestId,
        CancellationToken ct);

    /// <summary>Leases the next task that is due, or null.</summary>
    ValueTask<TaskLease?> TryLeaseAsync(string owner, DateTimeOffset now, DateTimeOffset until, CancellationToken ct);

    /// <summary>Counts a provider attempt and moves unstarted work to running. Null when the lease was lost or the task settled.</summary>
    ValueTask<TaskLease?> BeginAttemptAsync(TaskLease lease, CancellationToken ct);

    /// <summary>Settles an outcome under the lease and releases it. False when the lease was lost.</summary>
    ValueTask<bool> CompleteAsync(TaskLease lease, TaskOutcome outcome, DateTimeOffset now, CancellationToken ct);

    /// <summary>Moves one due database to release-pending and records the expiry. False when none was due.</summary>
    ValueTask<bool> ExpireNextAsync(DateTimeOffset now, CancellationToken ct);

    /// <summary>Makes the request's created database due now. False when it has none that is ready.</summary>
    ValueTask<bool> AdvanceExpiryAsync(string tenant, string requestId, DateTimeOffset now, CancellationToken ct);
}
