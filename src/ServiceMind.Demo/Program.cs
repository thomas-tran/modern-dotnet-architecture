using System.Net;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Npgsql;
using ServiceMind.Demo;
using ServiceMind.Demo.Equipment;
using ServiceMind.Demo.Knowledge;
using ServiceMind.Demo.Operations;
using ServiceMind.Demo.MajorIncidents;
using ServiceMind.Demo.Analytics;
using ServiceMind.Demo.Integrations;
using ServiceMind.Demo.Inventory;
using ServiceMind.Demo.Paging;
using ServiceMind.Demo.Automation;
using ServiceMind.Demo.ServiceDesk;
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
var deskOnly = !demo && config.GetValue<bool>("ServiceMind:DeskOnly");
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
    new EquipmentStore(sql).Initialise();
    new IncidentStore(sql, TimeProvider.System).Initialise();
    new PayrollStatusStore(sql, TimeProvider.System).Initialise();
    new KnowledgeStore(sql, TimeProvider.System).Initialise();
    AnalystCopilot.Initialise(sql);
    OperationsData.Initialise(sql);
    MajorData.Initialise(sql);
    SlaData.Initialise(sql);
    CalendarStore.Initialise(sql);
    IntegrationData.Initialise(sql);
    InventoryData.Initialise(sql);
    PagingStore.Initialise(sql);
    AutomationData.Initialise(sql);
    PilotQualificationStore.Initialise(sql);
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
    var equipment = new EquipmentStore(applicationSql);
    var incidents = new IncidentStore(applicationSql, TimeProvider.System);
    var payroll = new PayrollStatusStore(applicationSql, TimeProvider.System);
    var provider = new ProviderSimulator(Path.Combine(data!, "provider.db"));
    store.Initialise();
    equipment.Initialise();
    incidents.Initialise();
    payroll.Initialise();
    provider.Initialise();
    builder.Services.AddSingleton(store);
    builder.Services.AddSingleton(equipment);
    builder.Services.AddSingleton(incidents);
    builder.Services.AddSingleton(payroll);
    builder.Services.AddSingleton(provider);
    builder.Services.AddSingleton<IResourceProvider>(provider);
    builder.Services.AddHostedService<WorkflowWorker>();
}
else
{
    builder.Services.AddSingleton(database!);
    builder.Services.AddSingleton(new DemoStore(applicationSql));
    builder.Services.AddSingleton(new EquipmentStore(applicationSql));
    builder.Services.AddSingleton(new IncidentStore(applicationSql, TimeProvider.System));
    builder.Services.AddSingleton(new PayrollStatusStore(applicationSql, TimeProvider.System));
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

var knowledge = new KnowledgeStore(applicationSql, TimeProvider.System);
if (demo)
{
    knowledge.Initialise();
    AnalystCopilot.Initialise(applicationSql);
    OperationsData.Initialise(applicationSql);
    MajorData.Initialise(applicationSql);
    SlaData.Initialise(applicationSql);
    CalendarStore.Initialise(applicationSql);
    IntegrationData.Initialise(applicationSql);
    InventoryData.Initialise(applicationSql);
    PagingStore.Initialise(applicationSql);
    AutomationData.Initialise(applicationSql);
    PilotQualificationStore.Initialise(applicationSql);
}
builder.Services.AddSingleton(knowledge);
builder.Services.AddSingleton(_ => new CopilotRanker(config, demo));
builder.Services.AddSingleton(services =>
    new AnalystCopilot(applicationSql, TimeProvider.System, services.GetRequiredService<CopilotRanker>()));
builder.Services.AddSingleton(new CmdbStore(applicationSql, TimeProvider.System));
builder.Services.AddSingleton(new ProblemStore(applicationSql, TimeProvider.System));
builder.Services.AddSingleton(new ChangeStore(applicationSql, TimeProvider.System));
builder.Services.AddSingleton(services => new OperationsAdvice(applicationSql, services.GetRequiredService<CopilotRanker>()));
builder.Services.AddSingleton(new MajorIncidentStore(applicationSql,TimeProvider.System));
builder.Services.AddSingleton(new RecoveryStore(applicationSql,TimeProvider.System));
builder.Services.AddSingleton(services => new MajorDiagnosis(applicationSql,services.GetRequiredService<CopilotRanker>()));
builder.Services.AddSingleton(new SlaStore(applicationSql,TimeProvider.System));
builder.Services.AddSingleton(new AnalyticsStore(applicationSql,TimeProvider.System));
builder.Services.AddSingleton(new PredictiveStore(applicationSql,TimeProvider.System));
builder.Services.AddSingleton(new CalendarStore(applicationSql,TimeProvider.System));
builder.Services.AddSingleton(new MonitoringStore(applicationSql,TimeProvider.System));
IRemediationProvider remediationProvider=new DisabledRemediationProvider();
if(demo)
{
    var simulator=new SimulatedRemediationProvider(new Sql(Path.Combine(data!,"provider.db")),TimeProvider.System);
    simulator.Initialise();
    remediationProvider=simulator;
}
else if(!workerOnly&&!string.IsNullOrWhiteSpace(config["Remediation:BaseUrl"]))
    remediationProvider=new HttpRemediationProvider(config,profile!.Integration);
builder.Services.AddSingleton<IRemediationProvider>(_=>remediationProvider);
var recipeModel=new RecipeModel(demo||profile?.Integration==true||config.GetValue<bool>("Automation:PermitLearnedModel"));
var remediationStore=new RemediationStore(applicationSql,TimeProvider.System,remediationProvider,recipeModel);
builder.Services.AddSingleton(recipeModel);
builder.Services.AddSingleton(remediationStore);
builder.Services.AddSingleton(new AutomationStore(applicationSql,TimeProvider.System,recipeModel,remediationStore));
builder.Services.AddSingleton(new DiscoveryStore(applicationSql,TimeProvider.System));
IPagingProvider pagingProvider=new DisabledPagingProvider();
if(demo)
{
    var simulator=new SimulatedPagingProvider(new Sql(Path.Combine(data!,"provider.db")));
    simulator.Initialise();
    pagingProvider=simulator;
}
else if(!workerOnly&&config["Paging:Mode"]=="pagerduty")
    pagingProvider=new PagerDutyProvider(config,profile!.Integration);
builder.Services.AddSingleton<IPagingProvider>(_=>pagingProvider);
builder.Services.AddSingleton(new PagingStore(applicationSql,TimeProvider.System,pagingProvider));
builder.Services.AddSingleton(new QualificationStore(applicationSql,TimeProvider.System,mode,remediationProvider,pagingProvider,recipeModel));
builder.Services.AddSingleton(new PilotQualificationStore(applicationSql,TimeProvider.System,mode,config));

if (!workerOnly)
{
    if(pagingProvider is not DisabledPagingProvider&&config.GetValue("Paging:WorkerEnabled",true))builder.Services.AddHostedService<PagingWorker>();
    if(remediationProvider.Enabled&&config.GetValue("Remediation:WorkerEnabled",true))builder.Services.AddHostedService<RemediationWorker>();
    if(config.GetValue("Recovery:WorkerEnabled",true)) builder.Services.AddHostedService<RecoveryWorker>();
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
app.MapGet("/", () => Results.Redirect(File.Exists(workspaceEntry) ? "/workspace/index.html" : deskOnly ? "/desk.html" : "/index.html"));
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
            profile = "production", authenticated = true, id = actor.UserId, name = actor.DisplayName, deskOnly,
            actor.IsEmployee, actor.IsReviewer, actor.IsOperator, actor.IsContractor, actor.IsTrainer, actor.IsKnowledgePublisher, actor.IsChangeReviewer,
            actor.IsMajorCommander, actor.IsRecoveryReviewer, actor.IsAnalyticsViewer, actor.IsSlaManager, actor.IsRemediationOperator, actor.IsRemediationReviewer, actor.IsInventoryManager,actor.IsAutomationManager,actor.IsAutomationReviewer,
            deskQueues = DeskAccess.SupportQueues(actor), onCallQueues = DeskAccess.OnCallQueues(actor),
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

if (!deskOnly) api.MapOnboarding(demo);
api.MapEquipment();
api.MapServiceDesk();
api.MapKnowledge();
api.MapOperations();
api.MapMajorIncidents();
api.MapAnalytics();
api.MapIntegrations();
api.MapInventory();
api.MapPaging();
api.MapAutomation();

app.Run();
