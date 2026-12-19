using System.Net;

namespace ServiceMind.Api.Tests;

/// <summary>Who may use the Requests endpoints: a known lab actor of a caller kind the operation admits.</summary>
public sealed class CallerTests : IAsyncDisposable
{
    private readonly RequestsApi api = new();

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Maya")]
    [InlineData("mallory")]
    public async Task Missing_or_unknown_actor_is_unauthorised(string? actor)
    {
        using var response = await api.SendAsync(HttpMethod.Get, "/requests/R42", actor);

        await Reply.ProblemAsync(response, HttpStatusCode.Unauthorized, "lab-actor-required");
    }

    [Fact]
    public async Task Intake_without_an_actor_is_unauthorised_and_saves_nothing()
    {
        using var response = await api.SendAsync(HttpMethod.Post, "/requests", null,
            new { id = "R42", ticket = RequestsApi.Ticket });

        await Reply.ProblemAsync(response, HttpStatusCode.Unauthorized, "lab-actor-required");
        using var read = await api.SendAsync(HttpMethod.Get, "/requests/R42", "maya");
        await Reply.ProblemAsync(read, HttpStatusCode.NotFound, "request-not-found");
    }

    [Theory]
    [InlineData("POST", "/requests", """{"id":"R43","ticket":"Database."}""")]
    [InlineData("GET", "/requests/R42", null)]
    [InlineData("PUT", "/requests/R42/terms", """{"expectedRevision":1,"days":3}""")]
    [InlineData("POST", "/requests/R42/approval", """{"expectedRevision":1}""")]
    [InlineData("POST", "/requests/R42/cancellation", """{"expectedRevision":1}""")]
    public async Task Agent_is_denied_by_its_caller_kind_on_every_endpoint(string method, string path, string? json)
    {
        var pending = await api.PendingAsync(7);

        using var response = json is null
            ? await api.SendAsync(HttpMethod.Parse(method), path, "assistant")
            : await api.SendJsonAsync(HttpMethod.Parse(method), path, "assistant", json);

        await Reply.ProblemAsync(response, HttpStatusCode.Forbidden, "caller-kind-not-allowed");
        Assert.Equal(pending.GetRawText(), (await api.ReadAsync()).GetRawText());
        using var intake = await api.SendAsync(HttpMethod.Get, "/requests/R43", "maya");
        await Reply.ProblemAsync(intake, HttpStatusCode.NotFound, "request-not-found");
    }

    // The handler would answer 400 for this intake and 404 for this case. A 403 shows Sinew refused the caller kind
    // before any handler ran.
    [Theory]
    [InlineData("POST", "/requests", """{"id":"","ticket":""}""")]
    [InlineData("POST", "/requests/R404/approval", """{"expectedRevision":1}""")]
    [InlineData("PUT", "/requests/R404/terms", """{"expectedRevision":0,"days":99}""")]
    public async Task Agent_is_refused_before_the_handler_validates_or_looks_anything_up(string method, string path,
        string json)
    {
        using var response = await api.SendJsonAsync(HttpMethod.Parse(method), path, "assistant", json);

        await Reply.ProblemAsync(response, HttpStatusCode.Forbidden, "caller-kind-not-allowed");
    }

    // Body binding happens after the caller adapter, so a refused caller never learns whether its body would bind.
    [Theory]
    [InlineData(null, HttpStatusCode.Unauthorized, "lab-actor-required")]
    [InlineData("mallory", HttpStatusCode.Unauthorized, "lab-actor-required")]
    [InlineData("maya", HttpStatusCode.BadRequest, "invalid-body")]
    public async Task A_body_that_does_not_bind_is_judged_after_the_caller(string? actor, HttpStatusCode status,
        string reason)
    {
        using var response = await api.SendJsonAsync(HttpMethod.Post, "/requests", actor, "{not json");

        await Reply.ProblemAsync(response, status, reason);
    }

    [Fact]
    public async Task Host_saves_cases_in_the_configured_temporary_database()
    {
        await api.PendingAsync();

        Assert.True(File.Exists(api.Factory.DatabasePath), $"Expected the SQLite file at {api.Factory.DatabasePath}.");
    }

    public ValueTask DisposeAsync() => api.DisposeAsync();
}
