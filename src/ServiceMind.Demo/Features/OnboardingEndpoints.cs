using ServiceMind.Fulfilment;
using Sinew;

namespace ServiceMind.Demo;

/// <summary>
/// The workspace's plan routes. Each one calls <see cref="PlanViews"/>, which dispatches to the Requests module through
/// Sinew with the caller the API filter set, and reads Fulfilment for the tasks.
/// </summary>
internal static class OnboardingEndpoints
{
    internal static void MapOnboarding(this RouteGroupBuilder api, bool demo)
    {
        api.MapGet("/plans", async (PlanViews plans, CancellationToken ct) =>
            (await plans.ListAsync(ct)).ToHttp());
        api.MapPost("/plans", async (IntakeInput body, PlanViews plans, CancellationToken ct) =>
            (await plans.SubmitAsync(body, ct)).ToHttp());
        api.MapGet("/plans/{id}", async (string id, PlanViews plans, CancellationToken ct) =>
            (await plans.ReadAsync(id, progressOnly: false, ct)).ToHttp());
        api.MapGet("/plans/{id}/progress", async (string id, HttpContext http, PlanViews plans, IDispatcher dispatcher) =>
        {
            var initial = await plans.ReadAsync(id, progressOnly: true, http.RequestAborted);
            if (initial.Code != 200)
            {
                await initial.ToHttp().ExecuteAsync(http);
                return;
            }

            http.Response.ContentType = "text/event-stream";
            await http.Response.StartAsync(http.RequestAborted);
            await foreach (var item in dispatcher.StreamAsync(new StreamPlanProgress(id), http.RequestAborted))
            {
                await http.Response.WriteAsync($"data: {item}\n\n", http.RequestAborted);
                await http.Response.Body.FlushAsync(http.RequestAborted);
            }
        });
        api.MapPut("/plans/{id}/terms", async (string id, TermsInput input, PlanViews plans, CancellationToken ct) =>
            (await plans.ConfirmAsync(id, input, ct)).ToHttp());
        api.MapPost("/plans/{id}/approval", async (string id, RevisionInput input, HttpRequest request,
            PlanViews plans, CancellationToken ct) =>
            (await plans.ApproveAsync(id, input.ExpectedRevision, request.Headers["Idempotency-Key"].ToString(), ct))
            .ToHttp());
        api.MapPost("/plans/{id}/cancellation", async (string id, RevisionInput input, PlanViews plans,
            CancellationToken ct) => (await plans.CancelAsync(id, input.ExpectedRevision, ct)).ToHttp());
        api.MapPost("/plans/{id}/grant", async (string id, GrantInput input, PlanViews plans, CancellationToken ct) =>
            (await plans.GrantAsync(id, input.Enabled, ct)).ToHttp());
        api.MapPost("/assistant/status", async (ToolInput input, ICallerContextAccessor actor, PlanViews plans,
            CancellationToken ct) =>
            actor.Current.Kind == CallerKind.Agent
                ? (await plans.ReadAsync(input.PlanId, progressOnly: true, ct)).ToHttp()
                : Results.StatusCode(403));
        api.MapPost("/plans/{id}/training", async (string id, PlanViews plans, CancellationToken ct) =>
            (await plans.RecordTrainingAsync(id, ct)).ToHttp());
        api.MapPost("/plans/{id}/evidence/challenge", async (string id, PlanViews plans, CancellationToken ct) =>
            (await plans.ChallengeAsync(id, ct)).ToHttp());
        if (demo)
            api.MapPost("/plans/{id}/evidence/present", async (string id, ChallengeInput input, PlanViews plans,
                CredentialLab credentials, CancellationToken ct) =>
                (await plans.PresentAsync(id, input.Nonce, credentials, ct)).ToHttp());
        api.MapPost("/plans/{id}/evidence/verify", async (string id, EvidenceInput input, PlanViews plans,
            CancellationToken ct) => (await plans.VerifyAsync(id, input, ct)).ToHttp());
        if (demo)
        {
            api.MapPut("/operator/controls", (ControlInput input, DemoStore db, ICallerContextAccessor actor) =>
                db.SetControls((DemoActor)actor.Current, input).ToHttp());
            api.MapGet("/operator/controls", (DemoStore db, ICallerContextAccessor actor) =>
                actor.Current is DemoActor { IsOperator: true } ? Results.Ok(db.Controls()) : Results.StatusCode(403));
            api.MapPost("/operator/plans/{id}/expire-database", async (string id, PlanViews plans,
                FulfilmentOperations operations, CancellationToken ct) =>
                (await plans.ExpireDatabaseAsync(id, operations, ct)).ToHttp());
        }
        api.MapGet("/operator/plans/{id}/ledger", async (string id, PlanViews plans, IMessageLedger ledger,
            HttpContext http, CancellationToken ct) =>
            await plans.LedgerAsync(id, ledger, http.RequestServices.GetService<ProviderSimulator>(), ct));
    }
}
