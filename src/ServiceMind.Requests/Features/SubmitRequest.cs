using Sinew;

namespace ServiceMind.Requests;

[Access(Callers = CallerKinds.User)]
public sealed record SubmitRequest(string Id, string Ticket) : ICommand<CaseResult>;

public sealed class SubmitRequestHandler(RequestStore store, ICallerContextAccessor context)
    : ICommandHandler<SubmitRequest, CaseResult>
{
    public ValueTask<CaseResult> HandleAsync(SubmitRequest command, CancellationToken ct) =>
        new(store.Submit(context.Current, command.Id, command.Ticket, ct));
}
