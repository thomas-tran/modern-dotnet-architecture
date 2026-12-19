using Sinew;
using static ServiceMind.ServiceDesk.DispatchHttp;

namespace ServiceMind.ServiceDesk.Inventory;

public sealed record DiscoveredItem(string? ExternalId,string? Name,string? Kind,string? Criticality);
[Access(Callers=CallerKinds.Workload)]
public sealed record ObserveInventory(string? BatchId,string? Service,long Sequence,DiscoveredItem[]? Items):ICommand<DemoReply>;
public sealed class ObserveInventoryHandler(DiscoveryStore store,ICallerContextAccessor caller):ICommandHandler<ObserveInventory,DemoReply>
{
    public ValueTask<DemoReply> HandleAsync(ObserveInventory command,CancellationToken ct)=>new(store.Ingest((DemoActor)caller.Current,command));
}
[Access(Callers=CallerKinds.User)]
public sealed record ReadDiscovery(string? Service,string? After=null,string? Id=null):IQuery<DemoReply>;
public sealed class ReadDiscoveryHandler(DiscoveryStore store,ICallerContextAccessor caller):IQueryHandler<ReadDiscovery,DemoReply>
{
    public ValueTask<DemoReply> HandleAsync(ReadDiscovery query,CancellationToken ct)=>new(store.Read((DemoActor)caller.Current,query.Service,query.After,query.Id));
}
[Access(Callers=CallerKinds.User)]
public sealed record ReviewObservation(string Id,int ExpectedRevision,int? ExpectedCiRevision,string? Decision,string? Note):ICommand<DemoReply>;
public sealed class ReviewObservationHandler(DiscoveryStore store,ICallerContextAccessor caller):ICommandHandler<ReviewObservation,DemoReply>
{
    public ValueTask<DemoReply> HandleAsync(ReviewObservation command,CancellationToken ct)=>new(store.Review((DemoActor)caller.Current,command));
}
[Access(Callers=CallerKinds.User)]
public sealed record ReadInventoryHistory:IQuery<DemoReply>;
public sealed class ReadInventoryHistoryHandler(DiscoveryStore store,ICallerContextAccessor caller):IQueryHandler<ReadInventoryHistory,DemoReply>
{
    public ValueTask<DemoReply> HandleAsync(ReadInventoryHistory query,CancellationToken ct)=>new(store.History((DemoActor)caller.Current));
}

internal static class InventoryEndpoints
{
    internal static void MapInventory(this RouteGroupBuilder api)
    {
        var group=api.MapGroup("/discovery");
        group.MapPost("/batches",async(ObserveInventory command,IDispatcher dispatcher,CancellationToken ct)=>ToHttp(await dispatcher.TrySendAsync(command,ct)));
        group.MapGet("/observations",async(string? service,string? after,IDispatcher dispatcher,CancellationToken ct)=>ToHttp(await dispatcher.TrySendAsync(new ReadDiscovery(service,after),ct)));
        group.MapGet("/observations/{id}",async(string id,IDispatcher dispatcher,CancellationToken ct)=>ToHttp(await dispatcher.TrySendAsync(new ReadDiscovery(null,Id:id),ct)));
        group.MapPost("/observations/{id}/review",async(string id,ReviewObservation command,IDispatcher dispatcher,CancellationToken ct)=>ToHttp(await dispatcher.TrySendAsync(command with {Id=id},ct)));
        api.MapGet("/cmdb/dependency-history",async(IDispatcher dispatcher,CancellationToken ct)=>ToHttp(await dispatcher.TrySendAsync(new ReadInventoryHistory(),ct)));
    }
}
