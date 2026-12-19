using ServiceMind.Requests.Domain;
using ServiceMind.Requests.Persistence;
using Sinew;

namespace ServiceMind.Requests.Features;

/// <summary>Maya saves the ticket as case R42, awaiting terms. Repeating the same intake is safe.</summary>
[Access(Callers = CallerKinds.User)]
internal sealed record SubmitRequest(string? Id, string? Ticket) : ICommand<RequestOutcome>;

internal sealed class SubmitRequestHandler(IRequestsStore store, ICallerContextAccessor callers)
    : ICommandHandler<SubmitRequest, RequestOutcome>
{
    public async ValueTask<RequestOutcome> HandleAsync(SubmitRequest command, CancellationToken ct)
    {
        if (callers.Current is not { Tenant: { } tenant, UserId: { } requester })
            return RequestOutcome.Hidden;
        if (!CaseLifecycle.IsValidIntake(command.Id, command.Ticket))
            return new RequestOutcome.Invalid(RequestCodes.InvalidIntake);

        var id = command.Id!;
        var ticket = command.Ticket!;
        await using var uow = await store.BeginAsync(ct);
        var existing = await uow.FindAsync(tenant, id, ct);
        var verdict = CaseLifecycle.Submit(requester, id, ticket, existing);
        var created = new RequestCase(tenant, id, requester, ticket, CaseStates.AwaitingTerms, 0, null, null, null);
        if (verdict == IntakeVerdict.Create && !await uow.TryCreateAsync(created, ct))
        {
            // A concurrent intake inserted the ID first; judge this one against what it saved.
            existing = await uow.FindAsync(tenant, id, ct);
            verdict = CaseLifecycle.Submit(requester, id, ticket, existing);
        }

        switch (verdict)
        {
            case IntakeVerdict.Create:
                await uow.CommitAsync(ct);
                return new RequestOutcome.Saved(CaseView.From(created), Created: true);
            case IntakeVerdict.Repeat:
                return RequestOutcome.Ok(existing!);
            case IntakeVerdict.Changed:
                return RequestOutcome.Stale;
            case IntakeVerdict.Invalid:
                return new RequestOutcome.Invalid(RequestCodes.InvalidIntake);
            default:
                return RequestOutcome.Hidden;
        }
    }
}
