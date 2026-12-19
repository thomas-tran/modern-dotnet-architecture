using ServiceMind.Requests.Persistence;
using Sinew;

namespace ServiceMind.Requests.Features;

/// <summary>
/// Maya lets <paramref name="AgentId"/> read her case for a limited time, or revokes that grant. Only the requester can
/// grant it, and the agent then reads only while it acts for her and the grant is current (Chapter 22).
/// </summary>
[Access(Callers = CallerKinds.User)]
internal sealed record SetDelegation(string Id, string AgentId, bool Enabled) : ICommand<RequestOutcome>;

internal sealed class SetDelegationHandler(IRequestsStore store, ICallerContextAccessor callers, TimeProvider time,
    RequestsOptions options)
    : ICommandHandler<SetDelegation, RequestOutcome>
{
    public async ValueTask<RequestOutcome> HandleAsync(SetDelegation command, CancellationToken ct)
    {
        if (callers.Current is not { Tenant: { } tenant, UserId: { } requester } || string.IsNullOrWhiteSpace(command.AgentId))
            return RequestOutcome.Hidden;

        await using var uow = await store.BeginAsync(ct);
        var current = await uow.FindAsync(tenant, command.Id, ct);
        if (current is null || current.Requester != requester)
            return RequestOutcome.Hidden;

        await uow.SetDelegationAsync(current, command.AgentId, time.GetUtcNow() + options.DelegationLifetime,
            revoked: !command.Enabled, ct);
        await uow.CommitAsync(ct);
        return new RequestOutcome.Delegated(command.Enabled, options.DelegationLifetime);
    }
}

/// <summary>
/// An agent reads the case it acts for. The agent must act for the requester and hold a current, unrevoked grant for
/// this case; anything else is indistinguishable from a missing case.
/// </summary>
[Access(Callers = CallerKinds.Agent)]
internal sealed record ReadDelegated(string Id) : IQuery<RequestOutcome>;

internal sealed class ReadDelegatedHandler(IRequestsStore store, ICallerContextAccessor callers, TimeProvider time)
    : IQueryHandler<ReadDelegated, RequestOutcome>
{
    public async ValueTask<RequestOutcome> HandleAsync(ReadDelegated query, CancellationToken ct)
    {
        if (callers.Current is not { Kind: CallerKind.Agent, Tenant: { } tenant, ServiceId: { } agent, ActingFor: { } subject })
            return RequestOutcome.Hidden;

        var (found, _) = await store.ReadAsync(tenant, query.Id, subject, ct);
        if (found is null || found.Requester != subject)
            return RequestOutcome.Hidden;
        var status = await store.ReadStatusAsync(found, agent, time.GetUtcNow(), ct);
        return status.Delegated ? RequestOutcome.Ok(found) : RequestOutcome.Hidden;
    }
}
