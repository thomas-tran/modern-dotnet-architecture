using Sinew;
using static ServiceMind.ServiceDesk.DispatchHttp;

namespace ServiceMind.ServiceDesk.Equipment;

internal static class EquipmentEndpoints
{
    internal static void MapEquipment(this RouteGroupBuilder api)
    {
        var equipment = api.MapGroup("/equipment");
        equipment.MapGet("/catalogue", (ICallerContextAccessor caller) =>
            caller.Current.Kind == CallerKind.User
                ? Results.Ok(new { item = HeadsetCatalogue.Item, version = HeadsetCatalogue.Version, HeadsetCatalogue.Models })
                : Results.StatusCode(403));
        equipment.MapGet("/requests", async (IDispatcher dispatcher, CancellationToken ct) =>
            ToHttp(await dispatcher.TrySendAsync(new ListHeadsets(), ct)));
        equipment.MapPost("/requests", async (SubmitHeadset input, IDispatcher dispatcher, CancellationToken ct) =>
            ToHttp(await dispatcher.TrySendAsync(input, ct)));
        var request = equipment.MapGroup("/requests/{id}");
        request.MapGet("", async (string id, IDispatcher dispatcher, CancellationToken ct) =>
            ToHttp(await dispatcher.TrySendAsync(new ReadHeadset(id), ct)));
        request.MapPut("/terms", async (string id, HeadsetTermsInput input, IDispatcher dispatcher, CancellationToken ct) =>
            ToHttp(await dispatcher.TrySendAsync(new ReviseHeadset(id, input.ExpectedRevision, input.Model), ct)));
        request.MapPost("/decision", async (string id, HeadsetDecisionInput input, HttpRequest http,
            IDispatcher dispatcher, CancellationToken ct) =>
            ToHttp(await dispatcher.TrySendAsync(new DecideHeadset(id, input.ExpectedRevision, input.Outcome,
                http.Headers["Idempotency-Key"].ToString()), ct)));
        request.MapPost("/dispatch", async (string id, HeadsetDispatchInput input, IDispatcher dispatcher, CancellationToken ct) =>
            ToHttp(await dispatcher.TrySendAsync(new DispatchHeadset(id, input.ExpectedRevision, input.Reference), ct)));
        request.MapPost("/receipt", async (string id, RevisionInput input, IDispatcher dispatcher, CancellationToken ct) =>
            ToHttp(await dispatcher.TrySendAsync(new ReceiveHeadset(id, input.ExpectedRevision), ct)));
    }

    private sealed record HeadsetTermsInput(int ExpectedRevision, string? Model);
    private sealed record HeadsetDecisionInput(int ExpectedRevision, string? Outcome);
    private sealed record HeadsetDispatchInput(int ExpectedRevision, string? Reference);
}
