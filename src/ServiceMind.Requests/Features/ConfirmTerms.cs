using Sinew;

namespace ServiceMind.Requests;

[Access(Callers = CallerKinds.User)]
public sealed record ConfirmTerms(string Id, int ExpectedRevision, int Days) : ICommand<CaseResult>;

public sealed class ConfirmTermsHandler(RequestStore store, ICallerContextAccessor context)
    : ICommandHandler<ConfirmTerms, CaseResult>
{
    public ValueTask<CaseResult> HandleAsync(ConfirmTerms command, CancellationToken ct) =>
        new(store.Confirm(context.Current, command.Id, command.ExpectedRevision, command.Days, ct));
}
