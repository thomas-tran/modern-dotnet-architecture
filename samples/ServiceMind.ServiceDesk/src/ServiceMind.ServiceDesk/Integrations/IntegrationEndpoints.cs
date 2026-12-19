using Sinew;
using static ServiceMind.ServiceDesk.DispatchHttp;

namespace ServiceMind.ServiceDesk.Integrations;

internal static class IntegrationEndpoints
{
    internal static void MapIntegrations(this RouteGroupBuilder api)
    {
        var group=api.MapGroup("/integrations");
        group.MapGet("/monitoring/events",async(string? service,IDispatcher dispatcher,CancellationToken ct)=>ToHttp(await dispatcher.TrySendAsync(new ReadMonitoringEvents(service),ct)));
        group.MapPost("/monitoring/events",async(IngestMonitoringEvent command,IDispatcher dispatcher,CancellationToken ct)=>ToHttp(await dispatcher.TrySendAsync(command,ct)));
        group.MapGet("/remediations/assessment/{id}",async(string id,IDispatcher dispatcher,CancellationToken ct)=>ToHttp(await dispatcher.TrySendAsync(new AssessRemediation(id),ct)));
        group.MapGet("/remediations",async(string? service,IDispatcher dispatcher,CancellationToken ct)=>ToHttp(await dispatcher.TrySendAsync(new ReadRemediations(service,null),ct)));
        group.MapGet("/remediations/{id}",async(string id,IDispatcher dispatcher,CancellationToken ct)=>ToHttp(await dispatcher.TrySendAsync(new ReadRemediations(null,id),ct)));
        group.MapPost("/remediations",async(RequestRemediation command,IDispatcher dispatcher,CancellationToken ct)=>ToHttp(await dispatcher.TrySendAsync(command,ct)));
        group.MapPost("/remediations/{id}/actions",async(string id,RemediationAction input,IDispatcher dispatcher,CancellationToken ct)=>ToHttp(await dispatcher.TrySendAsync(new ActOnRemediation(id,input.ExpectedRevision,input.Action,input.Note),ct)));
    }
    private sealed record RemediationAction(int ExpectedRevision,string? Action,string? Note);
}
