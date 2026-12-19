using ServiceMind.Requests;
using ServiceMind.Requests.Api;
using Sinew;

var builder = WebApplication.CreateBuilder(args);
var listen = builder.Configuration["urls"] ?? "http://127.0.0.1:5081";
if (!Uri.TryCreate(listen, UriKind.Absolute, out var address)
    || address.Scheme != "http" || address.Host != "127.0.0.1" || address.AbsolutePath != "/")
    throw new InvalidOperationException("Use a single HTTP URL on 127.0.0.1 for this synthetic lab.");
builder.WebHost.UseUrls(listen);

// The reader labs use one SQLite file. A Requests connection string selects PostgreSQL for the durable stack.
var postgres = builder.Configuration.GetConnectionString("Requests");
builder.Services.AddSingleton<IAccessPolicyEvaluator, LabAccessPolicy>();
// A body that does not bind answers 400 in every environment, never the Development exception page.
builder.Services.Configure<RouteHandlerOptions>(routes => routes.ThrowOnBadRequest = false);
builder.Services.AddRequestsModule(requests =>
{
    if (!string.IsNullOrWhiteSpace(postgres))
        requests.UsePostgreSql(postgres);
    else
        requests.UseSqlite(builder.Configuration["database"] ?? "artifacts/requests.db");
    foreach (var reviewer in LabActor.Reviewers)
        requests.Reviewers.Add(reviewer);
});

var app = builder.Build();
await app.Services.InitialiseRequestsModuleAsync();

// Requests the endpoints never handle (a body that does not bind, an unknown route) still answer with problem details.
app.UseStatusCodePages(pages => LabProblems.ForStatus(pages.HttpContext).ExecuteAsync(pages.HttpContext));

// The lab's caller adapter runs before routing binds a body: loopback only, then one of four synthetic actors.
// A real host authenticates instead.
app.Use(async (http, next) =>
{
    if (!LabProblems.IsLoopback(http.Connection.RemoteIpAddress))
    {
        await LabProblems.NotLoopback.ExecuteAsync(http);
        return;
    }

    if (LabActor.Parse(http.Request.Headers["X-Lab-Actor"].ToString()) is not { } actor)
    {
        await LabProblems.ActorRequired.ExecuteAsync(http);
        return;
    }

    http.RequestServices.GetRequiredService<ICallerContextAccessor>().Set(actor);
    await next(http);
});
app.MapRequestsEndpoints();
await app.RunAsync();

/// <summary>Visible to WebApplicationFactory in the API tests.</summary>
public partial class Program;
