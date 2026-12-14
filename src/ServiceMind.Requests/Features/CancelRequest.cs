using Sinew;

namespace ServiceMind.Requests;

[Access(Callers = CallerKinds.User)]
public sealed record CancelRequest(string Id, int ExpectedRevision) : ICommand<CaseResult>;

public sealed class CancelRequestHandler(RequestStore store, ICallerContextAccessor context)
    : ICommandHandler<CancelRequest, CaseResult>
{
    public ValueTask<CaseResult> HandleAsync(CancelRequest command, CancellationToken ct) =>
        new(store.Cancel(context.Current, command.Id, command.ExpectedRevision, ct));
}
