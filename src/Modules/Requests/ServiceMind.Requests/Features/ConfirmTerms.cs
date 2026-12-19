using ServiceMind.Requests.Domain;
using ServiceMind.Requests.Persistence;
using Sinew;

namespace ServiceMind.Requests.Features;

/// <summary>
/// Maya confirms a duration from the catalogue and, where the host's reuse policy allows it, whether to reuse an
/// existing development database. Changed terms save the next revision, pending review.
/// </summary>
[Access(Callers = CallerKinds.User)]
internal sealed record ConfirmTerms(string Id, int ExpectedRevision, int Days, bool ReuseDatabase = false)
    : ICommand<RequestOutcome>;

internal sealed class ConfirmTermsHandler(IRequestsStore store, ICallerContextAccessor callers, RequestsOptions options)
    : ICommandHandler<ConfirmTerms, RequestOutcome>
{
    public async ValueTask<RequestOutcome> HandleAsync(ConfirmTerms command, CancellationToken ct)
    {
        if (callers.Current is not { Tenant: { } tenant, UserId: { } requester })
            return RequestOutcome.Hidden;

        await using var uow = await store.BeginAsync(ct);
        var current = await uow.FindAsync(tenant, command.Id, ct);
        switch (CaseLifecycle.ConfirmTerms(requester, current, command.ExpectedRevision, command.Days,
                    command.ReuseDatabase, options.DatabaseReuse))
        {
            case TermsVerdict.Hidden:
                return RequestOutcome.Hidden;
            case TermsVerdict.OutsideCatalogue:
                return new RequestOutcome.Invalid(RequestCodes.OutsideCatalogue);
            case TermsVerdict.ReuseUnavailable:
                return new RequestOutcome.Invalid(RequestCodes.ReuseUnavailable);
            case TermsVerdict.ReuseLimited:
                return new RequestOutcome.Invalid(RequestCodes.ReuseLimited);
            case TermsVerdict.Stale:
                return RequestOutcome.Stale;
            case TermsVerdict.Unchanged:
                return RequestOutcome.Ok(current!);
        }

        if (!await uow.TryReviseTermsAsync(tenant, command.Id, command.ExpectedRevision, command.Days,
                command.ReuseDatabase, ct))
            return RequestOutcome.Stale;

        await uow.CommitAsync(ct);
        return RequestOutcome.Ok(current! with
        {
            State = CaseStates.PendingReview,
            Revision = command.ExpectedRevision + 1,
            Days = command.Days,
            ReuseDatabase = command.ReuseDatabase
        });
    }
}
