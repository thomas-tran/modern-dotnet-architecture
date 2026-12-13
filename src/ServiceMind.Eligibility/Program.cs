using System.Text.Json.Serialization;
using ServiceMind.Eligibility;
using Sinew;

var builder = WebApplication.CreateSlimBuilder(args);
if (string.IsNullOrEmpty(builder.Configuration["urls"]))
{
    builder.WebHost.UseUrls("http://127.0.0.1:5080");
}
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.TypeInfoResolverChain.Insert(0, LabJson.Default));
builder.Services.AddSingleton<IAccessPolicyEvaluator, LabPolicies>();
builder.Services.AddSinew().AddEligibilityModule();

var app = builder.Build();
app.MapGet("/", () => Results.Content(LabPage.Html, "text/html"));
app.MapPost("/lab/eligibility", async (Scenario scenario, ICallerContextAccessor context,
    IDispatcher dispatcher, CancellationToken ct) =>
{
    var caller = LabCaller.FromScenario(scenario.Actor);
    if (caller is null || string.IsNullOrWhiteSpace(scenario.Ticket) || scenario.Ticket.Length > 1000)
        return TypedResults.BadRequest(new Decision("invalid", "Choose a lab actor and provide 1–1000 characters."));

    context.Set(caller);
    var result = await dispatcher.TrySendAsync(new CheckEligibility(scenario.Ticket), ct);
    if (result.IsSuccess)
        return Results.Ok(result.Value!);

    return result.Failure == FailureKind.Denied
        ? Results.Json(new Decision("denied", result.Problem!.Code), LabJson.Default.Decision, statusCode: 403)
        : Results.StatusCode(500);
});
app.Run();

public sealed record Scenario(string? Actor, string? Ticket);

[JsonSourceGenerationOptions(System.Text.Json.JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(Scenario))]
[JsonSerializable(typeof(Decision))]
internal partial class LabJson : JsonSerializerContext;
