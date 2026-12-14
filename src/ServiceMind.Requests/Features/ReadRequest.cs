using Sinew;

namespace ServiceMind.Requests;

[Access(Callers = CallerKinds.User)]
public sealed record ReadRequest(string Id) : IQuery<CaseResult>;

public sealed class ReadRequestHandler(RequestStore store, ICallerContextAccessor context)
    : IQueryHandler<ReadRequest, CaseResult>
{
    public ValueTask<CaseResult> HandleAsync(ReadRequest query, CancellationToken ct) =>
        new(store.Read(context.Current, query.Id, ct));
}
