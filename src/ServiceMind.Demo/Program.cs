using System.Net;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Npgsql;
using ServiceMind.Demo;
using Sinew;
using Sinew.Messaging;
using Sinew.Store.PostgreSql;

var builder = WebApplication.CreateBuilder(new WebApplicationOptions
{
    Args = args,
    WebRootPath = Path.Combine(AppContext.BaseDirectory, "wwwroot")
});
var config = builder.Configuration;
var mode = config["ServiceMind:Profile"] ?? "demo";
if (mode is not ("demo" or "integration" or "production"))
    throw new InvalidOperationException("Select demo, integration, or production.");
var demo = mode == "demo";
var profile = demo ? null : new ProductionProfile(config, mode == "integration");
if (profile is not null && profile.Role is not ("web" or "worker" or "migrate"))
    throw new InvalidOperationException("Select a web, worker, or migrate role.");
var workerOnly = profile?.Role == "worker";
var container = config.GetValue<bool>("Demo:Container");
var expectedHost = profile?.Integration == true || (demo && !container) ? "127.0.0.1" : "0.0.0.0";
var listen = config["urls"] ?? $"http://{expectedHost}:{(demo ? 5082 : 8080)}";
if (!Uri.TryCreate(listen, UriKind.Absolute, out var uri)
    || uri.Scheme != "http" || uri.Host != expectedHost || uri.PathAndQuery != "/" || uri.Fragment.Length != 0)
    throw new InvalidOperationException($"Use one HTTP URL on {expectedHost} behind the configured ingress.");
builder.WebHost.UseUrls(listen);
builder.WebHost.ConfigureKestrel(options => options.Limits.MaxRequestBodySize = 32768);
builder.Logging.AddFilter("Microsoft.AspNetCore", LogLevel.Warning);
builder.Logging.AddFilter("Microsoft.Hosting.Lifetime", LogLevel.Information);

using var database = profile?.Database();
if (profile?.Role == "migrate")
{
    new DemoStore(database!).Initialise();
    await PostgreSqlSchema.EnsureAsync(database!, BrokerMessaging.Schema, TimeProvider.System, CancellationToken.None);
    return;
}

var data = demo ? Path.GetFullPath(config["Demo:Data"] ?? "artifacts/demo") : null;
if (data is not null) Directory.CreateDirectory(data);
using var dataLock = demo ? new FileStream(Path.Combine(data!, "host.lock"), FileMode.OpenOrCreate,
    FileAccess.ReadWrite, FileShare.None) : null;

ProductionIdentity? identity = null;
if (demo)
{
    var store = new DemoStore(Path.Combine(data!, "application.db"));
    var provider = new ProviderSimulator(Path.Combine(data!, "provider.db"));
    store.Initialise();
    provider.Initialise();
    builder.Services.AddSingleton(store);
    builder.Services.AddSingleton(provider);
    builder.Services.AddSingleton<IResourceProvider>(provider);
    builder.Services.AddHostedService<WorkflowWorker>();
}
else
{
    builder.Services.AddSingleton(database!);
    builder.Services.AddSingleton(new DemoStore(database!));
    builder.Services.AddHealthChecks().AddCheck<PostgreSqlReadiness>("postgresql");
    if (workerOnly)
    {
        builder.Services.AddSingleton<IResourceProvider>(_ =>
        {
            if (profile!.Integration && !string.IsNullOrEmpty(config["Moodle:BaseUrl"]))
                return new IntegrationResourceProvider(config);
            return !profile.Integration && config["Provisioner:Mode"] == "azure"
                ? new AzureResourceProvider(config)
                : new HttpResourceProvider(config, profile.Integration);
        });
        builder.Services.AddProductionMessaging(database!, config, profile!.Integration);
        builder.Services.AddHostedService<WorkflowWorker>();
    }
    else
    {
        identity = profile!.ConfigureIdentity(builder.Services);
    }
}

if (!workerOnly)
{
    builder.Services.AddSingleton<CredentialLab>();
    // The generated module describes both the API and broker handlers.
    builder.Services.AddScoped<StoreTransactionAccessor>();
}
builder.Services.AddSingleton(_ => new IntakeAnalysis(config));
builder.Services.AddSinew().AddDemoModule();

var app = builder.Build();
app.Use(async (http, next) =>
{
    if (demo && !container && !IPAddress.IsLoopback(http.Connection.RemoteIpAddress ?? IPAddress.None))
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
app.MapGet("/health", () => Results.Ok(new { status = "running" }));
if (!demo)
    app.MapHealthChecks("/health/ready", new HealthCheckOptions());
if (workerOnly)
{
    app.Run();
    return;
}
app.UseDefaultFiles();
app.UseStaticFiles();

if (identity is not null)
{
    app.UseAuthentication();
    app.MapGet("/session", async (HttpContext http) =>
    {
        var (actor, cookie) = await identity.Authenticate(http);
        if (actor is null)
            return Results.Ok(new { profile = "production", authenticated = false, browser = identity.BrowserEnabled });
        var csrf = cookie ? http.RequestServices.GetRequiredService<IAntiforgery>().GetAndStoreTokens(http).RequestToken : null;
        return Results.Ok(new
        {
            profile = "production", authenticated = true, id = actor.UserId, name = actor.DisplayName,
            actor.IsEmployee, actor.IsReviewer, actor.IsOperator, actor.IsContractor, actor.IsTrainer,
            isAgent = actor.Kind == CallerKind.Agent, csrf, evidenceAudience = config["Evidence:Audience"]
        });
    });
    if (identity.BrowserEnabled)
    {
        app.MapGet("/signin", () => Results.Challenge(new AuthenticationProperties { RedirectUri = "/" },
            authenticationSchemes: [ProductionProfile.OpenId]));
        app.MapPost("/signout", async (HttpContext http, IAntiforgery antiforgery) =>
        {
            if (!await antiforgery.IsRequestValidAsync(http)) return Results.StatusCode(400);
            await http.SignOutAsync(ProductionProfile.Browser);
            return Results.NoContent();
        });
    }
}
else
{
    app.MapGet("/session", () => Results.Ok(new { profile = "demo" }));
}

var api = app.MapGroup("/api");
api.AddEndpointFilter(async (call, next) =>
{
    DemoActor? actor;
    if (identity is null)
        actor = DemoActor.Parse(call.HttpContext.Request.Headers["X-Demo-Actor"].ToString());
    else
    {
        var (verified, cookie) = await identity.Authenticate(call.HttpContext);
        actor = verified;
        if (actor is not null && cookie && !HttpMethods.IsGet(call.HttpContext.Request.Method)
            && !await call.HttpContext.RequestServices.GetRequiredService<IAntiforgery>().IsRequestValidAsync(call.HttpContext))
            return Results.Json(new { reason = "A current session anti-forgery token is required." }, statusCode: 400);
    }
    if (actor is null) return Results.Json(new { reason = "A valid ServiceMind identity is required." }, statusCode: 401);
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

app.Run();

static IResult ToHttp(DispatchResult<DemoReply> result)
{
    if (result.IsSuccess) return result.Value!.ToHttp();
    return result.Failure == FailureKind.Denied
        ? Results.Json(new { reason = result.Problem!.Code }, statusCode: 403)
        : Results.Json(new { reason = "The operation did not complete." }, statusCode: 500);
}
