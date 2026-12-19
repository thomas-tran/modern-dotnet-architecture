using ServiceMind.Requests.Domain;
using ServiceMind.Requests.Persistence;
using Sinew;

namespace ServiceMind.Requests.Features;

/// <summary>Maya confirms a duration from the catalogue. Changed terms save the next revision, pending review.</summary>
[Access(Callers = CallerKinds.User)]
internal sealed record ConfirmTerms(string Id, int ExpectedRevision, int Days) : ICommand<RequestOutcome>;

internal sealed class ConfirmTermsHandler(IRequestsStore store, ICallerContextAccessor callers)
    : ICommandHandler<ConfirmTerms, RequestOutcome>
{
    public async ValueTask<RequestOutcome> HandleAsync(ConfirmTerms command, CancellationToken ct)
    {
        if (callers.Current is not { Tenant: { } tenant, UserId: { } requester })
            return RequestOutcome.Hidden;

        await using var uow = await store.BeginAsync(ct);
        var current = await uow.FindAsync(tenant, command.Id, ct);
        switch (CaseLifecycle.ConfirmTerms(requester, current, command.ExpectedRevision, command.Days))
        {
            case TermsVerdict.Hidden:
                return RequestOutcome.Hidden;
            case TermsVerdict.OutsideCatalogue:
                return new RequestOutcome.Invalid(RequestCodes.OutsideCatalogue);
            case TermsVerdict.Stale:
                return RequestOutcome.Stale;
            case TermsVerdict.Unchanged:
                return RequestOutcome.Ok(current!);
        }

        if (!await uow.TryReviseTermsAsync(tenant, command.Id, command.ExpectedRevision, command.Days, ct))
            return RequestOutcome.Stale;

        await uow.CommitAsync(ct);
        return RequestOutcome.Ok(current! with
        {
            State = CaseStates.PendingReview,
            Revision = command.ExpectedRevision + 1,
            Days = command.Days
        });
    }
}
