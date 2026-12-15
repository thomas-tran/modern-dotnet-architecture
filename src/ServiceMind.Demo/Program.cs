using System.Net;
using ServiceMind.Demo;
using Sinew;

var builder = WebApplication.CreateBuilder(new WebApplicationOptions
{
    Args = args,
    WebRootPath = Path.Combine(AppContext.BaseDirectory, "wwwroot")
});
var container = builder.Configuration.GetValue<bool>("Demo:Container");
var listen = builder.Configuration["urls"] ?? "http://127.0.0.1:5082";
var expectedHost = container ? "0.0.0.0" : "127.0.0.1";
if (!Uri.TryCreate(listen, UriKind.Absolute, out var uri)
    || uri.Scheme != "http" || uri.Host != expectedHost || uri.PathAndQuery != "/" || uri.Fragment.Length != 0)
    throw new InvalidOperationException($"Use one HTTP URL on {expectedHost} for the synthetic demo.");
builder.WebHost.UseUrls(listen);
builder.WebHost.ConfigureKestrel(options => options.Limits.MaxRequestBodySize = 32768);
builder.Logging.AddFilter("Microsoft.AspNetCore", LogLevel.Warning);
builder.Logging.AddFilter("Microsoft.Hosting.Lifetime", LogLevel.Information);

var data = Path.GetFullPath(builder.Configuration["Demo:Data"] ?? "artifacts/demo");
Directory.CreateDirectory(data);
// One background worker owns the local persistent relay. OS locks release on exit or crash.
using var dataLock = new FileStream(Path.Combine(data, "host.lock"), FileMode.OpenOrCreate,
    FileAccess.ReadWrite, FileShare.None);
var store = new DemoStore(Path.Combine(data, "application.db"));
var provider = new ProviderSimulator(Path.Combine(data, "provider.db"));
store.Initialise();
provider.Initialise();
builder.Services.AddSingleton(store);
builder.Services.AddSingleton(provider);
builder.Services.AddSingleton<CredentialLab>();
builder.Services.AddSingleton(new IntakeAnalysis(builder.Configuration));
builder.Services.AddHostedService<WorkflowWorker>();
builder.Services.AddSinew().AddDemoModule();

var app = builder.Build();
app.Use(async (http, next) =>
{
    if (!container && !IPAddress.IsLoopback(http.Connection.RemoteIpAddress ?? IPAddress.None))
    {
        http.Response.StatusCode = 403;
        return;
    }
    http.Response.Headers.CacheControl = "no-store";
    http.Response.Headers.ContentSecurityPolicy =
        "default-src 'self'; object-src 'none'; frame-ancestors 'none'; base-uri 'none'";
    http.Response.Headers.XContentTypeOptions = "nosniff";
    await next(http);
});
app.UseDefaultFiles();
app.UseStaticFiles();
app.MapGet("/health", () => Results.Ok(new { status = "running" }));

var api = app.MapGroup("/api");
api.AddEndpointFilter(async (call, next) =>
{
    var actor = DemoActor.Parse(call.HttpContext.Request.Headers["X-Demo-Actor"].ToString());
    if (actor is null) return Results.Json(new { reason = "Select a synthetic actor." }, statusCode: 401);
    call.HttpContext.RequestServices.GetRequiredService<ICallerContextAccessor>().Set(actor);
    return await next(call);
});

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
api.MapPost("/plans/{id}/evidence/present", (string id, ChallengeInput input, CredentialLab credentials,
    ICallerContextAccessor actor) => credentials.Present((DemoActor)actor.Current, id, input.Nonce).ToHttp());
api.MapPost("/plans/{id}/evidence/verify", async (string id, EvidenceInput input, CredentialLab credentials,
    ICallerContextAccessor actor) => (await credentials.Accept((DemoActor)actor.Current, id, input)).ToHttp());
api.MapPut("/operator/controls", (ControlInput input, DemoStore db, ICallerContextAccessor actor) =>
    db.SetControls((DemoActor)actor.Current, input).ToHttp());
api.MapGet("/operator/controls", (DemoStore db, ICallerContextAccessor actor) =>
    actor.Current is DemoActor { IsOperator: true } ? Results.Ok(db.Controls()) : Results.StatusCode(403));
api.MapPost("/operator/plans/{id}/expire-database", (string id, DemoStore db, ICallerContextAccessor actor) =>
    db.ExpireDatabase((DemoActor)actor.Current, id).ToHttp());
api.MapGet("/operator/plans/{id}/ledger", (string id, DemoStore db, ProviderSimulator simulator,
    ICallerContextAccessor actor) => actor.Current is DemoActor { IsOperator: true } user
        ? db.ReadLedger(user, id, simulator).ToHttp() : Results.StatusCode(403));

app.Run();

static IResult ToHttp(DispatchResult<DemoReply> result)
{
    if (result.IsSuccess) return result.Value!.ToHttp();
    return result.Failure == FailureKind.Denied
        ? Results.Json(new { reason = result.Problem!.Code }, statusCode: 403)
        : Results.Json(new { reason = "The operation did not complete." }, statusCode: 500);
}
