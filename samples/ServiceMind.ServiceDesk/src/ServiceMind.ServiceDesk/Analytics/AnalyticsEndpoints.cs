using Sinew;
using static ServiceMind.ServiceDesk.DispatchHttp;

namespace ServiceMind.ServiceDesk.Analytics;

internal static class AnalyticsEndpoints
{
    internal static void MapAnalytics(this RouteGroupBuilder api)
    {
        var sla=api.MapGroup("/sla");
        sla.MapGet("/policies",async(string? service,IDispatcher dispatcher,CancellationToken ct)=>ToHttp(await dispatcher.TrySendAsync(new ReadSlaPolicies(service),ct)));
        sla.MapPost("/policies",async(PublishSlaPolicy command,IDispatcher dispatcher,CancellationToken ct)=>ToHttp(await dispatcher.TrySendAsync(command,ct)));
        sla.MapGet("/incidents/{id}",async(string id,IDispatcher dispatcher,CancellationToken ct)=>ToHttp(await dispatcher.TrySendAsync(new ReadIncidentSla(id),ct)));
        sla.MapGet("/calendars",async(string? service,IDispatcher dispatcher,CancellationToken ct)=>ToHttp(await dispatcher.TrySendAsync(new ReadCalendars(service),ct)));
        sla.MapPost("/calendars",async(PublishCalendar command,IDispatcher dispatcher,CancellationToken ct)=>ToHttp(await dispatcher.TrySendAsync(command,ct)));
        sla.MapGet("/calendars/preview",async(string? service,int version,long openedAt,long workingSeconds,IDispatcher dispatcher,CancellationToken ct)=>ToHttp(await dispatcher.TrySendAsync(new PreviewCalendar(service,version,openedAt,workingSeconds),ct)));
        var analytics=api.MapGroup("/analytics");
        analytics.MapGet("/dashboard",async(string? scope,string? service,int? days,IDispatcher dispatcher,CancellationToken ct)=>
            ToHttp(await dispatcher.TrySendAsync(new ReadAnalytics(scope,service,days??30),ct)));
        analytics.MapGet("/predictions",async(string? scope,string? service,int? days,IDispatcher dispatcher,CancellationToken ct)=>
            ToHttp(await dispatcher.TrySendAsync(new ReadPredictiveInsights(scope,service,days??30),ct)));
    }
}
