using ServiceMind.Requests.Domain;
using ServiceMind.Requests.Persistence;
using Sinew;

namespace ServiceMind.Requests.Features;

/// <summary>
/// Maya saves the ticket as case R42, awaiting terms. Repeating the same intake is safe. A host may attach the
/// duration its intake analysis suggested; the requester's assigned reviewer and contractor status come from the host's
/// <see cref="IRequesterProfiles"/>.
/// </summary>
[Access(Callers = CallerKinds.User)]
internal sealed record SubmitRequest(string? Id, string? Ticket, CaseCandidate? Candidate = null) : ICommand<RequestOutcome>;

internal sealed class SubmitRequestHandler(IRequestsStore store, ICallerContextAccessor callers,
    IRequesterProfiles profiles)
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
        var profile = await profiles.DescribeAsync(callers.Current, ct);
        await using var uow = await store.BeginAsync(ct);
        var existing = await uow.FindAsync(tenant, id, ct);
        var verdict = CaseLifecycle.Submit(requester, id, ticket, existing);
        var created = new RequestCase(tenant, id, requester, ticket, CaseStates.AwaitingTerms, 0, null, null, null,
            AssignedReviewer: profile.AssignedReviewer, Contractor: profile.Contractor, Candidate: command.Candidate);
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
                return new RequestOutcome.Saved(CaseView.From(created), Created: true) { Source = created };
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
