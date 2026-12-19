using Sinew;
using static ServiceMind.ServiceDesk.DispatchHttp;

namespace ServiceMind.ServiceDesk.Paging;

[Access(Callers=CallerKinds.User)]
public sealed record ReadPaging(string? IncidentId):IQuery<DemoReply>;
public sealed class ReadPagingHandler(PagingStore store,ICallerContextAccessor caller):IQueryHandler<ReadPaging,DemoReply>
{
    public ValueTask<DemoReply> HandleAsync(ReadPaging query,CancellationToken ct)=>new(store.Read((DemoActor)caller.Current,query.IncidentId));
}
internal static class PagingEndpoints
{
    internal static void MapPaging(this RouteGroupBuilder api)
    {
        api.MapGet("/paging/deliveries",async(IDispatcher dispatcher,CancellationToken ct)=>ToHttp(await dispatcher.TrySendAsync(new ReadPaging(null),ct)));
        api.MapGet("/paging/deliveries/{id}",async(string id,IDispatcher dispatcher,CancellationToken ct)=>ToHttp(await dispatcher.TrySendAsync(new ReadPaging(id),ct)));
    }
}
