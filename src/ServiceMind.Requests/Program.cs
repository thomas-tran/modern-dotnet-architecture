using System.Net;
using ServiceMind.Requests;
using Sinew;

var builder = WebApplication.CreateBuilder(args);
var listen = builder.Configuration["urls"] ?? "http://127.0.0.1:5081";
if (!Uri.TryCreate(listen, UriKind.Absolute, out var address)
    || address.Scheme != "http" || address.Host != "127.0.0.1" || address.AbsolutePath != "/")
    throw new InvalidOperationException("Use a single HTTP URL on 127.0.0.1 for this synthetic lab.");
builder.WebHost.UseUrls(listen);

var database = new RequestStore(builder.Configuration["database"] ?? "artifacts/requests.db");
database.Initialise();
builder.Services.AddSingleton(database);
builder.Services.AddSingleton<IAccessPolicyEvaluator, ReviewPolicy>();
builder.Services.AddSinew().AddRequestsModule();

var app = builder.Build();
var requests = app.MapGroup("/requests");
requests.AddEndpointFilter(async (call, next) =>
{
    var http = call.HttpContext;
    if (!IPAddress.Loopback.Equals(http.Connection.RemoteIpAddress))
        return Results.StatusCode(403);
    var caller = RequestActor.Parse(http.Request.Headers["X-Lab-Actor"].ToString());
    if (caller is null)
        return Results.Json(new { reason = "lab-actor-required" }, statusCode: 401);
    http.RequestServices.GetRequiredService<ICallerContextAccessor>().Set(caller);
    return await next(call);
});
requests.MapPost("/", async (Intake body, IDispatcher dispatch, CancellationToken ct) =>
{
    if (body.Id is not { Length: > 0 and <= 64 } id
        || !id.All(c => char.IsAsciiLetterOrDigit(c) || c == '-')
        || string.IsNullOrWhiteSpace(body.Ticket) || body.Ticket.Length > 1000)
        return Results.BadRequest(new { reason = "invalid-intake" });

    return ToHttp(await dispatch.TrySendAsync(new SubmitRequest(id, body.Ticket), ct));
});
requests.MapGet("/{id}", async (string id, IDispatcher dispatch, CancellationToken ct) =>
    ToHttp(await dispatch.TrySendAsync(new ReadRequest(id), ct)));
requests.MapPut("/{id}/terms", async (string id, Terms body, IDispatcher dispatch, CancellationToken ct) =>
    ToHttp(await dispatch.TrySendAsync(new ConfirmTerms(id, body.ExpectedRevision, body.Days), ct)));
requests.MapPost("/{id}/approval", async (string id, Review body, IDispatcher dispatch, CancellationToken ct) =>
    ToHttp(await dispatch.TrySendAsync(new ApproveRequest(id, body.ExpectedRevision), ct)));
requests.MapPost("/{id}/cancellation", async (string id, Review body, IDispatcher dispatch, CancellationToken ct) =>
    ToHttp(await dispatch.TrySendAsync(new CancelRequest(id, body.ExpectedRevision), ct)));
app.Run();

static IResult ToHttp(DispatchResult<CaseResult> result)
{
    if (!result.IsSuccess)
        return result.Failure == FailureKind.Denied
            ? Results.Json(new { reason = result.Problem!.Code }, statusCode: 403)
            : Results.StatusCode(500);

    return result.Value! switch
    {
        { Status: 201, Case: { } created } => Results.Created($"/requests/{created.Id}", created),
        { Status: 200, Case: { } saved } => Results.Ok(saved),
        var failure => Results.Json(new { reason = failure.Reason }, statusCode: failure.Status)
    };
}

public sealed record Intake(string? Id, string? Ticket);
public sealed record Terms(int ExpectedRevision, int Days);
public sealed record Review(int ExpectedRevision);
