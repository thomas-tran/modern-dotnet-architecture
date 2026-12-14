using Sinew;

namespace ServiceMind.Requests;

[Access(Policy = "Requests.Review", Callers = CallerKinds.User)]
public sealed record ApproveRequest(string Id, int ExpectedRevision) : ICommand<CaseResult>;

public sealed class ApproveRequestHandler(RequestStore store, ICallerContextAccessor context)
    : ICommandHandler<ApproveRequest, CaseResult>
{
    public ValueTask<CaseResult> HandleAsync(ApproveRequest command, CancellationToken ct) =>
        new(store.Approve(context.Current, command.Id, command.ExpectedRevision, ct));
}
