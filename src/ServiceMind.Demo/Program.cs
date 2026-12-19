using System.Net;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using ServiceMind.Demo;
using ServiceMind.Fulfilment;
using ServiceMind.Requests;
using ServiceMind.Requests.Contracts;
using Sinew;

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
var migrate = profile?.Role == "migrate";
var data = demo ? Path.GetFullPath(config["Demo:Data"] ?? "artifacts/demo") : null;
if (data is not null) Directory.CreateDirectory(data);
using var dataLock = demo ? new FileStream(Path.Combine(data!, "host.lock"), FileMode.OpenOrCreate,
    FileAccess.ReadWrite, FileShare.None) : null;

// The modules keep their own data: a SQLite file each in the demo profile, one schema each in PostgreSQL, where they
// stage their messages in Sinew's outbox in the same transaction. The host supplies identity, access policy and the
// ports each module asks for.
builder.Services.AddSingleton<IAccessPolicyEvaluator, DemoAccessPolicy>();
builder.Services.AddSingleton<IRequesterProfiles, DemoRequesterProfiles>();
builder.Services.AddSingleton<ITrainingAssignments, FulfilmentTrainingAssignments>();
builder.Services.AddRequestsModule(requests =>
{
    if (demo)
    {
        requests.UseSqlite(Path.Combine(data!, "requests.db"));
        requests.Reviewers.Add(new RequestsReviewer("inventory", "priya"));
        requests.AllowDatabaseReuse(3, "maya");
        return;
    }

    requests.UsePostgreSql(database!);
    requests.MessagingSchema = BrokerMessaging.Schema;
    // The migrate role records the configured reviewer's grant for the configured tenant.
    if (Guid.TryParse(config["Identity:TenantId"], out var tenant)
        && Guid.TryParse(config["Identity:ReviewerObjectId"], out var reviewer))
        requests.Reviewers.Add(new RequestsReviewer(tenant.ToString(), reviewer.ToString()));
});
builder.Services.AddFulfilmentModule(fulfilment =>
{
    if (demo)
    {
        fulfilment.UseSqlite(Path.Combine(data!, "fulfilment.db"));
        return;
    }

    fulfilment.UsePostgreSql(database!);
    fulfilment.MessagingSchema = BrokerMessaging.Schema;
});

if (migrate)
{
    // Creates every module's schema, Sinew's messaging schema and the history tables the host still keeps.
    new DemoStore(new Sql(database!)).Initialise();
    await using var migration = builder.Build();
    await migration.Services.InitialiseRequestsModuleAsync();
    await migration.Services.InitialiseFulfilmentModuleAsync();
    return;
}

ProductionIdentity? identity = null;
if (demo)
{
    var store = new DemoStore(new Sql(Path.Combine(data!, "application.db")));
    store.Initialise();
    var simulator = FulfilmentProviders.Simulator(Path.Combine(data!, "provider.db"));
    simulator.Initialise();
    (string, Sql)[] outboxes =
    [
        ("requests", new Sql(Path.Combine(data!, "requests.db"))),
        ("fulfilment", new Sql(Path.Combine(data!, "fulfilment.db")))
    ];
    builder.Services.AddSingleton(store);
    builder.Services.AddSingleton(simulator);
    builder.Services.AddSingleton<IProviderWorkGate, DemoProviderGate>();
    builder.Services.AddFulfilmentWorker(_ => new DemoProvider(simulator, store));
    builder.Services.AddSingleton<IMessageLedger>(new LocalMessageLedger(store, outboxes));
    builder.Services.AddHostedService(services => new LocalRelay(store, outboxes,
        services.GetRequiredService<IServiceScopeFactory>(), services.GetRequiredService<ILogger<LocalRelay>>()));
}
else
{
    builder.Services.AddSingleton(database!);
    builder.Services.AddSingleton(new DemoStore(new Sql(database!)));
    builder.Services.AddSingleton<IMessageLedger>(new SinewMessageLedger(database!));
    builder.Services.AddHealthChecks().AddCheck<PostgreSqlReadiness>("postgresql");
    if (workerOnly)
    {
        // Only the worker holds provider and learning-system credentials.
        var provider = profile!.Integration
            ? string.IsNullOrEmpty(config["Moodle:BaseUrl"])
                ? FulfilmentProviders.HttpProvisioner(config, integration: true)
                : FulfilmentProviders.Integration(config)
            : config["Provisioner:Mode"] == "azure"
                ? FulfilmentProviders.Azure(config)
                : FulfilmentProviders.HttpProvisioner(config, integration: false);
        builder.Services.AddFulfilmentWorker(_ => provider);
        if (provider is ITrainingCompletionSource training)
        {
            builder.Services.AddSingleton(training);
            builder.Services.AddRequestsTrainingPoller();
        }
        builder.Services.AddProductionMessaging(database!, config, profile.Integration);
    }
    else
    {
        identity = profile!.ConfigureIdentity(builder.Services);
    }
}

if (!workerOnly)
{
    builder.Services.AddSingleton<CredentialLab>();
    builder.Services.AddSingleton<IEvidenceVerifier>(services => services.GetRequiredService<CredentialLab>());
    builder.Services.AddScoped<PlanViews>();
}
builder.Services.AddSingleton(_ => new IntakeAnalysis(config));
builder.Services.AddSinew().AddDemoModule();

var app = builder.Build();
if (demo)
{
    await app.Services.InitialiseRequestsModuleAsync();
    await app.Services.InitialiseFulfilmentModuleAsync();
}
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
app.UseStaticFiles();
var workspaceEntry = Path.Combine(app.Environment.WebRootPath, "workspace", "index.html");
app.MapGet("/", () => Results.Redirect(File.Exists(workspaceEntry) ? "/workspace/index.html" : "/index.html"));
app.MapGet("/workspace", () => File.Exists(workspaceEntry) ? Results.Redirect("/workspace/index.html") : Results.NotFound());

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

api.MapOnboarding(demo);

app.Run();
