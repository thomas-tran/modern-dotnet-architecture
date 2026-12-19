namespace ServiceMind.Fulfilment.Contracts;

/// <summary>One task of a request as Fulfilment holds it.</summary>
/// <param name="Kind">The task kind, for example database.</param>
/// <param name="OperationId">The task's operation identity.</param>
/// <param name="State">queued, running, uncertain, ready, release-pending, released, preserved, cancelled or needs-attention.</param>
/// <param name="Reference">The provider's reference once known.</param>
/// <param name="Attributable">Whether this operation created the resource, so releasing it is Fulfilment's duty.</param>
/// <param name="Detail">A sentence about the latest outcome.</param>
/// <param name="NeedsTraining">Whether the task waits for current training evidence before it starts.</param>
/// <param name="Attempts">How many provider attempts were made.</param>
public sealed record FulfilmentTask(
    string Kind,
    string OperationId,
    string State,
    string? Reference,
    bool Attributable,
    string? Detail,
    bool NeedsTraining,
    int Attempts);

/// <summary>A request's fulfilment job: whether Fulfilment has recorded its cancellation, and its tasks.</summary>
/// <param name="OperationId">The allocation identity the approval assigned, O7.</param>
/// <param name="Cancelled">Whether Fulfilment has applied the cancel instruction.</param>
/// <param name="Tasks">The tasks, in catalogue order.</param>
public sealed record FulfilmentJob(string OperationId, bool Cancelled, IReadOnlyList<FulfilmentTask> Tasks);

/// <summary>One activity Fulfilment recorded for a task, such as a lost reply or a confirmed release.</summary>
/// <param name="Activity">What happened: one of <see cref="FulfilmentActivities"/>.</param>
/// <param name="Task">The task kind, for example database.</param>
/// <param name="OperationId">The task's operation identity.</param>
/// <param name="Detail">A sentence for people reading the history.</param>
/// <param name="OccurredAt">When Fulfilment recorded it, in UTC.</param>
public sealed record FulfilmentActivity(
    string Activity,
    string Task,
    string OperationId,
    string Detail,
    DateTimeOffset OccurredAt);

/// <summary>
/// The in-process read Fulfilment offers other modules and hosts. It is a trusted read: the caller decides who may see
/// the request before it shows these facts.
/// </summary>
public interface IFulfilmentReader
{
    /// <summary>The job for <paramref name="requestId"/>, or null until Fulfilment has received its instruction.</summary>
    ValueTask<FulfilmentJob?> ReadJobAsync(string tenant, string requestId, CancellationToken ct);

    /// <summary>The activities recorded for <paramref name="requestId"/>'s tasks, newest first, at most 40.</summary>
    ValueTask<IReadOnlyList<FulfilmentActivity>> ReadActivityAsync(string tenant, string requestId,
        CancellationToken ct);
}
