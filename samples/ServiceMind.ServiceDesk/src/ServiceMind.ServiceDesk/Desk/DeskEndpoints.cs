using Sinew;
using static ServiceMind.ServiceDesk.DispatchHttp;

namespace ServiceMind.ServiceDesk.Desk;

internal static class DeskEndpoints
{
    internal static void MapServiceDesk(this RouteGroupBuilder api)
    {
        var desk = api.MapGroup("/desk");
        desk.MapGet("/incidents", async (IDispatcher dispatcher, CancellationToken ct) =>
            ToHttp(await dispatcher.TrySendAsync(new ReadIncidents(), ct)));
        desk.MapGet("/incidents/{id}", async (string id, IDispatcher dispatcher, CancellationToken ct) =>
            ToHttp(await dispatcher.TrySendAsync(new ReadIncidents(id), ct)));
        desk.MapPost("/incidents", async (ReportIncident command, IDispatcher dispatcher, CancellationToken ct) =>
            ToHttp(await dispatcher.TrySendAsync(command, ct)));
        desk.MapPost("/incidents/{id}/actions", async (string id, IncidentAction input, IDispatcher dispatcher, CancellationToken ct) =>
            ToHttp(await dispatcher.TrySendAsync(new ActOnIncident(id, input.ExpectedRevision, input.Action, input.Note, input.Queue), ct)));
        desk.MapGet("/on-call", async (IDispatcher dispatcher, CancellationToken ct) =>
            ToHttp(await dispatcher.TrySendAsync(new ReadOnCallAlerts(), ct)));

        var payroll = desk.MapGroup("/payroll");
        payroll.MapGet("/updates", async (IDispatcher dispatcher, CancellationToken ct) =>
            ToHttp(await dispatcher.TrySendAsync(new ReadPayrollUpdates(), ct)));
        payroll.MapPost("/updates", async (DraftPayrollUpdate command, IDispatcher dispatcher, CancellationToken ct) =>
            ToHttp(await dispatcher.TrySendAsync(command, ct)));
        payroll.MapPost("/updates/{id}/publication", async (string id, Publication input, IDispatcher dispatcher, CancellationToken ct) =>
            ToHttp(await dispatcher.TrySendAsync(new PublishPayrollUpdate(id, input.ExpectedVersion), ct)));
        payroll.MapPost("/lookups", async (CheckPayrollStatus command, IDispatcher dispatcher, CancellationToken ct) =>
            ToHttp(await dispatcher.TrySendAsync(command, ct)));
    }

    private sealed record IncidentAction(int ExpectedRevision, string? Action, string? Note, string? Queue);
    private sealed record Publication(int ExpectedVersion);
}
