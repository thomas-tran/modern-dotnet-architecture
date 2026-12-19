using System.Net;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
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
    var sql = new Sql(database!);
    new DemoStore(sql).Initialise();
    await PostgreSqlSchema.EnsureAsync(database!, BrokerMessaging.Schema, TimeProvider.System, CancellationToken.None);
    return;
}

var data = demo ? Path.GetFullPath(config["Demo:Data"] ?? "artifacts/demo") : null;
if (data is not null) Directory.CreateDirectory(data);
using var dataLock = demo ? new FileStream(Path.Combine(data!, "host.lock"), FileMode.OpenOrCreate,
    FileAccess.ReadWrite, FileShare.None) : null;

ProductionIdentity? identity = null;
var applicationSql = demo ? new Sql(Path.Combine(data!, "application.db")) : new Sql(database!);
if (demo)
{
    var store = new DemoStore(applicationSql);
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
    builder.Services.AddSingleton(new DemoStore(applicationSql));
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
