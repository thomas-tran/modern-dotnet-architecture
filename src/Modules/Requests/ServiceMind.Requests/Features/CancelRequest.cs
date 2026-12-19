using ServiceMind.Requests.Contracts;
using ServiceMind.Requests.Domain;
using ServiceMind.Requests.Persistence;
using Sinew;
using Sinew.Messaging;

namespace ServiceMind.Requests.Features;

/// <summary>
/// Maya cancels her case. An approved case keeps D4 and O7, and Fulfilment is told to stop O7 in the same
/// transaction as the cancellation.
/// </summary>
[Access(Callers = CallerKinds.User)]
internal sealed record CancelRequest(string Id, int ExpectedRevision) : ICommand<RequestOutcome>;

internal sealed class CancelRequestHandler(
    IRequestsStore store,
    RequestsOutbox outbox,
    ICallerContextAccessor callers,
    TimeProvider time)
    : ICommandHandler<CancelRequest, RequestOutcome>
{
    public async ValueTask<RequestOutcome> HandleAsync(CancelRequest command, CancellationToken ct)
    {
        if (callers.Current is not { Tenant: { } tenant, UserId: { } requester })
            return RequestOutcome.Hidden;

        await using var uow = await store.BeginAsync(ct);
        // A second pass only runs on PostgreSQL, when an approval committed between the read and the update.
        for (var pass = 0; pass < 2; pass++)
        {
            var current = await uow.FindAsync(tenant, command.Id, ct);
            switch (CaseLifecycle.Cancel(requester, current, command.ExpectedRevision))
            {
                case CancelVerdict.Hidden:
                    return RequestOutcome.Hidden;
                case CancelVerdict.Stale:
                    return RequestOutcome.Stale;
                case CancelVerdict.AlreadyCancelled:
                    return RequestOutcome.Ok(current!);
            }

            if (!await uow.TryCancelAsync(tenant, command.Id, command.ExpectedRevision, current!.State, ct))
                continue;

            if (current.OperationId is { } operation)
            {
                await outbox.StageAsync(uow.Messages,
                    new CancelOperationV1(current.Id, current.Revision, operation, time.GetUtcNow()),
                    new StageOptions { Tenant = tenant, CorrelationId = current.Id, CausationId = current.DecisionId }, ct);
            }

            await uow.CommitAsync(ct);
            return RequestOutcome.Ok(current with { State = CaseStates.Cancelled });
        }

        return RequestOutcome.Stale;
    }
}
