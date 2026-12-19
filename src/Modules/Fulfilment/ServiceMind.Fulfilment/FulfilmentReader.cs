using ServiceMind.Fulfilment.Contracts;
using ServiceMind.Fulfilment.Persistence;

namespace ServiceMind.Fulfilment;

/// <summary>The trusted in-process read other modules and hosts use, over the module's own store.</summary>
internal sealed class FulfilmentReader(IFulfilmentStore store) : IFulfilmentReader
{
    public async ValueTask<FulfilmentJob?> ReadJobAsync(string tenant, string requestId, CancellationToken ct)
    {
        var (job, tasks) = await store.ReadJobAsync(tenant, requestId, ct);
        if (job is null || job.AcceptedAt is null)
            return null;
        return new FulfilmentJob(job.Allocation, job.CancelledAt is not null, tasks.Select(task => new FulfilmentTask(
            task.Kind, task.Operation, task.State, task.Reference, task.Attributable, task.Detail, task.NeedsTraining,
            task.Attempts)).ToArray());
    }

    public ValueTask<IReadOnlyList<FulfilmentActivity>> ReadActivityAsync(string tenant, string requestId,
        CancellationToken ct) =>
        store.ReadActivityAsync(tenant, requestId, ct);
}
