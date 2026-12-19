using System.Net;
using System.Text.Json;

namespace ServiceMind.Api.Tests;

/// <summary>Terms, approval and cancellation of R42 over HTTP.</summary>
public sealed class ReviewTests : IAsyncDisposable
{
    private readonly RequestsApi api = new();

    [Fact]
    public async Task Terms_return_the_next_revision_pending_review()
    {
        await api.PendingAsync();

        using var response = await api.SendAsync(HttpMethod.Put, "/requests/R42/terms", "maya",
            new { expectedRevision = 0, days = 7 });

        var pending = await Reply.CaseAsync(response, HttpStatusCode.OK);
        Assert.Equal("pending-review", pending.GetProperty("state").GetString());
        Assert.Equal(1, pending.GetProperty("revision").GetInt32());
        Assert.Equal(7, pending.GetProperty("days").GetInt32());
    }

    [Fact]
    public async Task Terms_against_a_stale_revision_conflict()
    {
        await api.PendingAsync(7);

        using var response = await api.SendAsync(HttpMethod.Put, "/requests/R42/terms", "maya",
            new { expectedRevision = 0, days = 3 });

        await Reply.ProblemAsync(response, HttpStatusCode.Conflict, "request-changed");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(8)]
    public async Task Terms_outside_the_catalogue_are_rejected(int days)
    {
        await api.PendingAsync();

        using var response = await api.SendAsync(HttpMethod.Put, "/requests/R42/terms", "maya",
            new { expectedRevision = 0, days });

        await Reply.ProblemAsync(response, HttpStatusCode.BadRequest, "duration-outside-catalogue");
    }

    [Fact]
    public async Task Terms_from_the_reviewer_are_hidden()
    {
        await api.PendingAsync();

        using var response = await api.SendAsync(HttpMethod.Put, "/requests/R42/terms", "priya",
            new { expectedRevision = 0, days = 7 });

        await Reply.ProblemAsync(response, HttpStatusCode.NotFound, "request-not-found");
    }

    [Fact]
    public async Task Approval_by_the_reviewer_returns_the_saved_decision()
    {
        await api.PendingAsync(7, 3);

        using var response = await api.SendAsync(HttpMethod.Post, "/requests/R42/approval", "priya",
            new { expectedRevision = 2 });

        var approved = await Reply.CaseAsync(response, HttpStatusCode.OK);
        Assert.Equal("approved", approved.GetProperty("state").GetString());
        Assert.Equal(2, approved.GetProperty("revision").GetInt32());
        Assert.Equal(3, approved.GetProperty("days").GetInt32());
        Assert.Matches("^[0-9a-f]{32}$", approved.GetProperty("decisionId").GetString());
        Assert.Matches("^[0-9a-f]{32}$", approved.GetProperty("operationId").GetString());
        Assert.Equal(approved.GetRawText(), (await api.ReadAsync()).GetRawText());
    }

    [Fact]
    public async Task Approval_by_the_requester_is_denied_by_the_review_policy()
    {
        await api.PendingAsync(7, 3);

        using var response = await api.SendAsync(HttpMethod.Post, "/requests/R42/approval", "maya",
            new { expectedRevision = 2 });

        await Reply.ProblemAsync(response, HttpStatusCode.Forbidden, "policy-denied");
        Assert.Equal("pending-review", (await api.ReadAsync()).GetProperty("state").GetString());
    }

    [Fact]
    public async Task Approval_by_the_agent_is_denied_by_its_caller_kind()
    {
        await api.PendingAsync(7, 3);

        using var response = await api.SendAsync(HttpMethod.Post, "/requests/R42/approval", "assistant",
            new { expectedRevision = 2 });

        await Reply.ProblemAsync(response, HttpStatusCode.Forbidden, "caller-kind-not-allowed");
        Assert.Equal("pending-review", (await api.ReadAsync()).GetProperty("state").GetString());
    }

    [Fact]
    public async Task Self_approval_by_the_reviewer_is_refused()
    {
        using (var created = await api.SendAsync(HttpMethod.Post, "/requests", "priya",
            new { id = "R-self", ticket = "Database." }))
            await Reply.CaseAsync(created, HttpStatusCode.Created);
        using (var terms = await api.SendAsync(HttpMethod.Put, "/requests/R-self/terms", "priya",
            new { expectedRevision = 0, days = 3 }))
            await Reply.CaseAsync(terms, HttpStatusCode.OK);

        using var response = await api.SendAsync(HttpMethod.Post, "/requests/R-self/approval", "priya",
            new { expectedRevision = 1 });

        await Reply.ProblemAsync(response, HttpStatusCode.Forbidden, "self-approval");
    }

    [Fact]
    public async Task Approval_of_a_stale_revision_conflicts()
    {
        await api.PendingAsync(7, 3);

        using var response = await api.SendAsync(HttpMethod.Post, "/requests/R42/approval", "priya",
            new { expectedRevision = 1 });

        await Reply.ProblemAsync(response, HttpStatusCode.Conflict, "request-changed");
    }

    [Fact]
    public async Task Repeated_approval_without_a_retry_key_conflicts_and_keeps_the_first_decision()
    {
        var approved = await api.ApprovedAsync();

        using var response = await api.SendAsync(HttpMethod.Post, "/requests/R42/approval", "priya",
            new { expectedRevision = 2 });

        await Reply.ProblemAsync(response, HttpStatusCode.Conflict, "request-changed");
        Assert.Equal(approved.GetRawText(), (await api.ReadAsync()).GetRawText());
    }

    [Fact]
    public async Task A_retry_with_the_same_idempotency_key_returns_the_same_decision()
    {
        var approved = await api.ApprovedAsync(retryKey: "approve-r42");

        using var response = await api.SendAsync(HttpMethod.Post, "/requests/R42/approval", "priya",
            new { expectedRevision = 2 }, "approve-r42");

        Assert.Equal(approved.GetRawText(), (await Reply.CaseAsync(response, HttpStatusCode.OK)).GetRawText());
    }

    [Fact]
    public async Task Reusing_an_idempotency_key_for_another_revision_conflicts()
    {
        await api.ApprovedAsync(retryKey: "approve-r42");

        using var response = await api.SendAsync(HttpMethod.Post, "/requests/R42/approval", "priya",
            new { expectedRevision = 1 }, "approve-r42");

        await Reply.ProblemAsync(response, HttpStatusCode.Conflict, "retry-key-reused");
    }

    [Fact]
    public async Task A_malformed_idempotency_key_is_rejected()
    {
        await api.PendingAsync(7, 3);

        using var response = await api.SendAsync(HttpMethod.Post, "/requests/R42/approval", "priya",
            new { expectedRevision = 2 }, "approve r42");

        await Reply.ProblemAsync(response, HttpStatusCode.BadRequest, "invalid-retry-key");
        Assert.Equal("pending-review", (await api.ReadAsync()).GetProperty("state").GetString());
    }

    [Fact]
    public async Task Approval_from_another_tenant_is_hidden()
    {
        await api.PendingAsync(7, 3);

        using var response = await api.SendAsync(HttpMethod.Post, "/requests/R42/approval", "other-reviewer",
            new { expectedRevision = 2 });

        await Reply.ProblemAsync(response, HttpStatusCode.NotFound, "request-not-found");
    }

    [Fact]
    public async Task Cancellation_after_approval_keeps_the_decision_and_operation()
    {
        var approved = await api.ApprovedAsync();

        using var response = await api.SendAsync(HttpMethod.Post, "/requests/R42/cancellation", "maya",
            new { expectedRevision = 2 });

        var cancelled = await Reply.CaseAsync(response, HttpStatusCode.OK);
        Assert.Equal("cancelled", cancelled.GetProperty("state").GetString());
        Assert.Equal(2, cancelled.GetProperty("revision").GetInt32());
        AssertSameText(approved, cancelled, "decisionId");
        AssertSameText(approved, cancelled, "operationId");
        Assert.Equal(cancelled.GetRawText(), (await api.ReadAsync()).GetRawText());
    }

    [Fact]
    public async Task Repeated_cancellation_returns_200()
    {
        await api.ApprovedAsync();
        using (var first = await api.SendAsync(HttpMethod.Post, "/requests/R42/cancellation", "maya",
            new { expectedRevision = 2 }))
            await Reply.CaseAsync(first, HttpStatusCode.OK);

        using var response = await api.SendAsync(HttpMethod.Post, "/requests/R42/cancellation", "maya",
            new { expectedRevision = 2 });

        Assert.Equal("cancelled", (await Reply.CaseAsync(response, HttpStatusCode.OK)).GetProperty("state").GetString());
    }

    [Theory]
    [InlineData("maya", 1, HttpStatusCode.Conflict, "request-changed")]
    [InlineData("priya", 2, HttpStatusCode.NotFound, "request-not-found")]
    public async Task Cancellation_is_refused_for_a_stale_revision_or_another_caller(string actor, int revision,
        HttpStatusCode status, string reason)
    {
        var approved = await api.ApprovedAsync();

        using var response = await api.SendAsync(HttpMethod.Post, "/requests/R42/cancellation", actor,
            new { expectedRevision = revision });

        await Reply.ProblemAsync(response, status, reason);
        Assert.Equal(approved.GetRawText(), (await api.ReadAsync()).GetRawText());
    }

    public ValueTask DisposeAsync() => api.DisposeAsync();

    private static void AssertSameText(JsonElement expected, JsonElement actual, string field) =>
        Assert.Equal(expected.GetProperty(field).GetString(), actual.GetProperty(field).GetString());
}
