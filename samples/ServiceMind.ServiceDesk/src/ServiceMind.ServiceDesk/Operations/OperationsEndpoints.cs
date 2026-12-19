using Sinew;
using static ServiceMind.ServiceDesk.DispatchHttp;

namespace ServiceMind.ServiceDesk.Operations;

internal static class OperationsEndpoints
{
    internal static void MapOperations(this RouteGroupBuilder api)
    {
        var cmdb = api.MapGroup("/cmdb/items");
        cmdb.MapGet("",async (string? service,IDispatcher dispatcher,CancellationToken ct) => ToHttp(await dispatcher.TrySendAsync(new ReadConfiguration(service),ct)));
        cmdb.MapGet("/{id}",async (string id,IDispatcher dispatcher,CancellationToken ct) => ToHttp(await dispatcher.TrySendAsync(new ReadConfiguration(null,id),ct)));
        cmdb.MapPost("",async (CreateCi command,IDispatcher dispatcher,CancellationToken ct) => ToHttp(await dispatcher.TrySendAsync(command,ct)));
        cmdb.MapPut("/{id}",async (string id,UpdateCi command,IDispatcher dispatcher,CancellationToken ct) => ToHttp(await dispatcher.TrySendAsync(command with { Id=id },ct)));
        cmdb.MapPost("/{id}/dependencies",async (string id,UpdateDependency command,IDispatcher dispatcher,CancellationToken ct) => ToHttp(await dispatcher.TrySendAsync(command with { Id=id },ct)));

        var problems = api.MapGroup("/problems");
        problems.MapGet("",async (string? service,IDispatcher dispatcher,CancellationToken ct) => ToHttp(await dispatcher.TrySendAsync(new ReadProblems(service),ct)));
        problems.MapGet("/correlations",async (string? service,string? anchorId,IDispatcher dispatcher,CancellationToken ct) => ToHttp(await dispatcher.TrySendAsync(new CorrelateIncidents(service,anchorId),ct)));
        problems.MapGet("/{id}",async (string id,IDispatcher dispatcher,CancellationToken ct) => ToHttp(await dispatcher.TrySendAsync(new ReadProblems(null,id),ct)));
        problems.MapPost("",async (CreateProblem command,IDispatcher dispatcher,CancellationToken ct) => ToHttp(await dispatcher.TrySendAsync(command,ct)));
        problems.MapPost("/{id}/actions",async (string id,ActOnProblem command,IDispatcher dispatcher,CancellationToken ct) => ToHttp(await dispatcher.TrySendAsync(command with { Id=id },ct)));

        var changes = api.MapGroup("/changes");
        changes.MapGet("",async (string? service,IDispatcher dispatcher,CancellationToken ct) => ToHttp(await dispatcher.TrySendAsync(new ReadChanges(service),ct)));
        changes.MapGet("/{id}",async (string id,IDispatcher dispatcher,CancellationToken ct) => ToHttp(await dispatcher.TrySendAsync(new ReadChanges(null,id),ct)));
        changes.MapPost("",async (CreateChange command,IDispatcher dispatcher,CancellationToken ct) => ToHttp(await dispatcher.TrySendAsync(command,ct)));
        changes.MapPut("/{id}",async (string id,ReviseChange command,IDispatcher dispatcher,CancellationToken ct) => ToHttp(await dispatcher.TrySendAsync(command with { Id=id },ct)));
        changes.MapPost("/{id}/actions",async (string id,ActOnChange command,IDispatcher dispatcher,CancellationToken ct) => ToHttp(await dispatcher.TrySendAsync(command with { Id=id },ct)));

        api.MapGet("/operations/advice/{kind}/{id}",async (string kind,string id,int revision,IDispatcher dispatcher,CancellationToken ct) =>
            ToHttp(await dispatcher.TrySendAsync(new ReadOperationsAdvice(kind,id,revision),ct)));
    }
}
