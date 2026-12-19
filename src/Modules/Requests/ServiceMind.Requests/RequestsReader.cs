using ServiceMind.Requests.Contracts;
using ServiceMind.Requests.Domain;
using ServiceMind.Requests.Persistence;

namespace ServiceMind.Requests;

/// <summary>The trusted in-process read other modules use, over the module's own store.</summary>
internal sealed class RequestsReader(IRequestsStore store, TimeProvider time) : IRequestsReader
{
    public async ValueTask<RequestStartFacts?> CheckStartAsync(string tenant, string requestId, int revision,
        CancellationToken ct)
    {
        var (found, _) = await store.ReadAsync(tenant, requestId, string.Empty, ct);
        if (found is null)
            return null;
        var status = await store.ReadStatusAsync(found with { Revision = revision }, null, time.GetUtcNow(), ct);
        var approved = found.State is (CaseStates.Approved or CaseStates.Ready) && found.Revision == revision;
        return new RequestStartFacts(approved,
            found.Requester, found.Contractor, found.ReuseDatabase, found.Days ?? 0, status.TrainingCurrent);
    }
}
