using System.Net;

namespace ServiceMind.Api.Tests;

/// <summary>
/// Every refusal the host decides is RFC 9457 problem details, served as <c>application/problem+json</c>, with the
/// status's type and title, a detail sentence and a stable <c>reason</c> extension that scripts match on.
/// </summary>
public sealed class ErrorShapeTests : IAsyncDisposable
{
    private readonly RequestsApi api = new();

    [Fact]
    public async Task Errors_are_problem_details_with_a_reason()
    {
        await api.PendingAsync(7);
        var refusals = new (HttpMethod Method, string Path, string? Actor, object? Body, HttpStatusCode Status,
            string Reason)[]
        {
            (HttpMethod.Get, "/requests/R42", null, null, HttpStatusCode.Unauthorized, "lab-actor-required"),
            (HttpMethod.Post, "/requests", "maya", new { id = "", ticket = "Database." }, HttpStatusCode.BadRequest,
                "invalid-intake"),
            (HttpMethod.Put, "/requests/R42/terms", "maya", new { expectedRevision = 1, days = 9 },
                HttpStatusCode.BadRequest, "duration-outside-catalogue"),
            (HttpMethod.Get, "/requests/R42", "assistant", null, HttpStatusCode.Forbidden, "caller-kind-not-allowed"),
            (HttpMethod.Post, "/requests/R42/approval", "maya", new { expectedRevision = 1 }, HttpStatusCode.Forbidden,
                "policy-denied"),
            (HttpMethod.Get, "/requests/R42", "other-reviewer", null, HttpStatusCode.NotFound, "request-not-found"),
            (HttpMethod.Put, "/requests/R42/terms", "maya", new { expectedRevision = 0, days = 3 },
                HttpStatusCode.Conflict, "request-changed"),
        };

        foreach (var (method, path, actor, body, status, reason) in refusals)
        {
            using var response = await api.SendAsync(method, path, actor, body);

            await Reply.ProblemAsync(response, status, reason);
        }
    }

    [Fact]
    public async Task Requests_no_handler_accepts_are_problem_details_too()
    {
        using var malformed = await api.SendJsonAsync(HttpMethod.Put, "/requests/R42/terms", "maya", "{not json");
        await Reply.ProblemAsync(malformed, HttpStatusCode.BadRequest, "invalid-body");

        using var empty = await api.SendJsonAsync(HttpMethod.Post, "/requests/R42/approval", "priya", "");
        await Reply.ProblemAsync(empty, HttpStatusCode.BadRequest, "invalid-body");

        using var text = await api.SendTextAsync(HttpMethod.Post, "/requests", "maya", "R42");
        await Reply.ProblemAsync(text, HttpStatusCode.UnsupportedMediaType, "json-required");

        using var unknown = await api.SendAsync(HttpMethod.Get, "/cases/R42", "maya");
        await Reply.ProblemAsync(unknown, HttpStatusCode.NotFound, "route-not-found");

        using var method = await api.SendAsync(HttpMethod.Delete, "/requests/R42", "maya");
        await Reply.ProblemAsync(method, HttpStatusCode.MethodNotAllowed, "method-not-allowed");
    }

    [Fact]
    public async Task A_sinew_refusal_does_not_reveal_internal_type_names()
    {
        using var response = await api.SendAsync(HttpMethod.Get, "/requests/R42", "assistant");

        var problem = await Reply.ProblemAsync(response, HttpStatusCode.Forbidden, "caller-kind-not-allowed");
        Assert.DoesNotContain("ServiceMind.", problem.GetRawText(), StringComparison.Ordinal);
    }

    public ValueTask DisposeAsync() => api.DisposeAsync();
}
