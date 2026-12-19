using ServiceMind.Requests.Domain;
using ServiceMind.Requests.Persistence;
using Sinew;

namespace ServiceMind.Requests.Features;

/// <summary>
/// The cases the caller may see in their tenant, newest first: their own, those assigned to them as a reviewer and,
/// for an operator, all of them.
/// </summary>
[Access(Callers = CallerKinds.User)]
internal sealed record ListRequests : IQuery<RequestOutcome>;

internal sealed class ListRequestsHandler(IRequestsStore store, ICallerContextAccessor callers)
    : IQueryHandler<ListRequests, RequestOutcome>
{
    public async ValueTask<RequestOutcome> HandleAsync(ListRequests query, CancellationToken ct)
    {
        if (callers.Current is not { Tenant: { } tenant, UserId: { } reader })
            return new RequestOutcome.Listed([]);

        var cases = await store.ListAsync(tenant, ct);
        if (RequestRoles.IsOperator(callers.Current))
            return new RequestOutcome.Listed(cases);
        var caller = new Reviewer(tenant, reader, Human: true, await store.IsReviewerAsync(tenant, reader, ct));
        return new RequestOutcome.Listed(cases.Where(item => ApprovalPolicy.CanSee(caller, item.Review)).ToList());
    }
}
