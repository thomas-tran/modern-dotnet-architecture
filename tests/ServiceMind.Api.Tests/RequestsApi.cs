using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

namespace ServiceMind.Api.Tests;

/// <summary>An HTTP client for one in-memory Requests host, with the lab header and the shared arrangements.</summary>
internal sealed class RequestsApi : IAsyncDisposable
{
    public const string Ticket = "Development database for 7 days.";

    private readonly HttpClient client;

    public RequestsApi()
        : this(IPAddress.Loopback)
    {
    }

    public RequestsApi(IPAddress? remoteAddress)
    {
        Factory = new RequestsApiFactory(remoteAddress);
        client = Factory.CreateClient();
    }

    public RequestsApiFactory Factory { get; }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, string? actor, object? body = null,
        string? retryKey = null) =>
        SendAsync(method, path, actor, body is null ? null : JsonContent.Create(body), retryKey);

    public Task<HttpResponseMessage> SendJsonAsync(HttpMethod method, string path, string? actor, string json) =>
        SendAsync(method, path, actor, new StringContent(json, Encoding.UTF8, "application/json"), null);

    public Task<HttpResponseMessage> SendTextAsync(HttpMethod method, string path, string? actor, string text) =>
        SendAsync(method, path, actor, new StringContent(text, Encoding.UTF8, "text/plain"), null);

    /// <summary>Maya submits R42 and confirms each set of terms in turn.</summary>
    public async Task<JsonElement> PendingAsync(params int[] terms)
    {
        using var created = await SendAsync(HttpMethod.Post, "/requests", "maya", new { id = "R42", ticket = Ticket });
        var current = await Reply.CaseAsync(created, HttpStatusCode.Created);
        foreach (var days in terms)
        {
            var revision = current.GetProperty("revision").GetInt32();
            using var confirmed = await SendAsync(HttpMethod.Put, "/requests/R42/terms", "maya",
                new { expectedRevision = revision, days });
            current = await Reply.CaseAsync(confirmed, HttpStatusCode.OK);
        }

        return current;
    }

    /// <summary>R42 at revision 2 (seven days, then three) approved by Priya.</summary>
    public async Task<JsonElement> ApprovedAsync(string? retryKey = null)
    {
        await PendingAsync(7, 3);
        using var approved = await SendAsync(HttpMethod.Post, "/requests/R42/approval", "priya",
            new { expectedRevision = 2 }, retryKey);
        return await Reply.CaseAsync(approved, HttpStatusCode.OK);
    }

    public async Task<JsonElement> ReadAsync(string actor = "maya")
    {
        using var response = await SendAsync(HttpMethod.Get, "/requests/R42", actor);
        return await Reply.CaseAsync(response, HttpStatusCode.OK);
    }

    public async ValueTask DisposeAsync()
    {
        client.Dispose();
        await Factory.DisposeAsync();
    }

    private async Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, string? actor,
        HttpContent? content, string? retryKey)
    {
        using var request = new HttpRequestMessage(method, path) { Content = content };
        if (actor is not null)
            request.Headers.Add("X-Lab-Actor", actor);
        if (retryKey is not null)
            request.Headers.Add("Idempotency-Key", retryKey);
        return await client.SendAsync(request, Token);
    }
}

/// <summary>Assertions over the host's JSON replies.</summary>
internal static class Reply
{
    public static readonly string[] CaseFields =
        ["days", "decisionId", "id", "operationId", "revision", "state", "ticket"];

    public static readonly string[] ProblemFields = ["detail", "reason", "status", "title", "type"];

    /// <summary>A saved case: the expected status, JSON, and exactly the seven case fields.</summary>
    public static async Task<JsonElement> CaseAsync(HttpResponseMessage response, HttpStatusCode status)
    {
        var body = await JsonAsync(response, status, "application/json");
        Assert.Equal("utf-8", response.Content.Headers.ContentType?.CharSet);
        Assert.Equal(CaseFields, body.EnumerateObject().Select(field => field.Name).Order(StringComparer.Ordinal));
        return body;
    }

    /// <summary>
    /// A refusal: RFC 9457 problem details with the status's type and title, the same status in the body, a detail
    /// sentence and the stable <c>reason</c> code clients match on.
    /// </summary>
    public static async Task<JsonElement> ProblemAsync(HttpResponseMessage response, HttpStatusCode status,
        string reason)
    {
        var body = await JsonAsync(response, status, "application/problem+json");
        Assert.Equal(ProblemFields, body.EnumerateObject().Select(field => field.Name).Order(StringComparer.Ordinal));
        Assert.StartsWith("https://tools.ietf.org/html/rfc9110#section-15.", body.GetProperty("type").GetString(),
            StringComparison.Ordinal);
        Assert.False(string.IsNullOrWhiteSpace(body.GetProperty("title").GetString()));
        Assert.Equal((int)status, body.GetProperty("status").GetInt32());
        Assert.False(string.IsNullOrWhiteSpace(body.GetProperty("detail").GetString()));
        Assert.Equal(reason, body.GetProperty("reason").GetString());
        return body;
    }

    public static async Task<JsonElement> JsonAsync(HttpResponseMessage response, HttpStatusCode status,
        string mediaType)
    {
        var text = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.True(status == response.StatusCode, $"Expected {(int)status}, got {(int)response.StatusCode}: {text}");
        Assert.Equal(mediaType, response.Content.Headers.ContentType?.MediaType);
        using var document = JsonDocument.Parse(text);
        Assert.Equal(JsonValueKind.Object, document.RootElement.ValueKind);
        return document.RootElement.Clone();
    }
}
