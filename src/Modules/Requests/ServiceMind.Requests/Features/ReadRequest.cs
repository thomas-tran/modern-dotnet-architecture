using ServiceMind.Requests.Domain;
using ServiceMind.Requests.Persistence;
using Sinew;

namespace ServiceMind.Requests.Features;

/// <summary>
/// The requester and an assigned reviewer of the same tenant can read a case, and so can an operator of that tenant.
/// Everyone else gets 404.
/// </summary>
[Access(Callers = CallerKinds.User)]
internal sealed record ReadRequest(string Id) : IQuery<RequestOutcome>;

internal sealed class ReadRequestHandler(IRequestsStore store, ICallerContextAccessor callers)
    : IQueryHandler<ReadRequest, RequestOutcome>
{
    public async ValueTask<RequestOutcome> HandleAsync(ReadRequest query, CancellationToken ct)
    {
        if (callers.Current is not { Tenant: { } tenant, UserId: { } reader })
            return RequestOutcome.Hidden;

        var (found, assigned) = await store.ReadAsync(tenant, query.Id, reader, ct);
        var caller = new Reviewer(tenant, reader, Human: true, assigned);
        return found is not null && (ApprovalPolicy.CanSee(caller, found.Review) || RequestRoles.IsOperator(callers.Current))
            ? RequestOutcome.Ok(found)
            : RequestOutcome.Hidden;
    }
}
