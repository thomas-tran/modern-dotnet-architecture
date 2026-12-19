using Sinew;
using static ServiceMind.Demo.DispatchHttp;

namespace ServiceMind.Demo;

internal static class OnboardingEndpoints
{
    internal static void MapOnboarding(this RouteGroupBuilder api, bool demo)
    {
        api.MapGet("/plans", (DemoStore db, ICallerContextAccessor actor) =>
            Results.Ok(db.List((DemoActor)actor.Current)));
        api.MapPost("/plans", async (IntakeInput body, IDispatcher dispatcher, CancellationToken ct) =>
            ToHttp(await dispatcher.TrySendAsync(new SubmitPlan(body.Id, body.Ticket), ct)));
        api.MapGet("/plans/{id}", async (string id, IDispatcher dispatcher, CancellationToken ct) =>
            ToHttp(await dispatcher.TrySendAsync(new ReadPlan(id), ct)));
        api.MapGet("/plans/{id}/progress", async (string id, HttpContext http, DemoStore db,
            ICallerContextAccessor caller, IDispatcher dispatcher) =>
        {
            var initial = db.Read((DemoActor)caller.Current, id, progressOnly: true);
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
        api.MapPut("/plans/{id}/terms", async (string id, TermsInput input, IDispatcher dispatcher, CancellationToken ct) =>
            ToHttp(await dispatcher.TrySendAsync(new ConfirmPlan(id, input.ExpectedRevision, input.Days, input.ReuseDatabase), ct)));
        api.MapPost("/plans/{id}/approval", async (string id, RevisionInput input, HttpRequest request,
            IDispatcher dispatcher, CancellationToken ct) =>
            ToHttp(await dispatcher.TrySendAsync(new ApprovePlan(id, input.ExpectedRevision,
                request.Headers["Idempotency-Key"].ToString()), ct)));
        api.MapPost("/plans/{id}/cancellation", async (string id, RevisionInput input,
            IDispatcher dispatcher, CancellationToken ct) =>
            ToHttp(await dispatcher.TrySendAsync(new CancelPlan(id, input.ExpectedRevision), ct)));
        api.MapPost("/plans/{id}/grant", (string id, GrantInput input, DemoStore db, ICallerContextAccessor actor) =>
            db.SetGrant((DemoActor)actor.Current, id, input.Enabled).ToHttp());
        api.MapPost("/assistant/status", async (ToolInput input, ICallerContextAccessor actor, IDispatcher dispatcher,
            CancellationToken ct) =>
            actor.Current.Kind == CallerKind.Agent
                ? ToHttp(await dispatcher.TrySendAsync(new ReadPlan(input.PlanId), ct))
                : Results.StatusCode(403));
        api.MapPost("/plans/{id}/training", (string id, DemoStore db, ICallerContextAccessor actor) =>
            db.CompleteInternalTraining((DemoActor)actor.Current, id).ToHttp());
        api.MapPost("/plans/{id}/evidence/challenge", (string id, DemoStore db, ICallerContextAccessor actor) =>
            db.CreateChallenge((DemoActor)actor.Current, id).ToHttp());
        if (demo)
            api.MapPost("/plans/{id}/evidence/present", (string id, ChallengeInput input, CredentialLab credentials,
            ICallerContextAccessor actor) => credentials.Present((DemoActor)actor.Current, id, input.Nonce).ToHttp());
        api.MapPost("/plans/{id}/evidence/verify", async (string id, EvidenceInput input, CredentialLab credentials,
            ICallerContextAccessor actor) => (await credentials.Accept((DemoActor)actor.Current, id, input)).ToHttp());
        if (demo)
        {
            api.MapPut("/operator/controls", (ControlInput input, DemoStore db, ICallerContextAccessor actor) =>
                db.SetControls((DemoActor)actor.Current, input).ToHttp());
            api.MapGet("/operator/controls", (DemoStore db, ICallerContextAccessor actor) =>
                actor.Current is DemoActor { IsOperator: true } ? Results.Ok(db.Controls()) : Results.StatusCode(403));
            api.MapPost("/operator/plans/{id}/expire-database", (string id, DemoStore db, ICallerContextAccessor actor) =>
                db.ExpireDatabase((DemoActor)actor.Current, id).ToHttp());
        }
        api.MapGet("/operator/plans/{id}/ledger", (string id, DemoStore db, HttpContext http, ICallerContextAccessor actor) => actor.Current is DemoActor { IsOperator: true } user
                ? db.ReadLedger(user, id, http.RequestServices.GetService<ProviderSimulator>()).ToHttp() : Results.StatusCode(403));
    }
}
