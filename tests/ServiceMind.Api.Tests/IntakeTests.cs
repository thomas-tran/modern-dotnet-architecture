using System.Net;
using System.Text.Json;

namespace ServiceMind.Api.Tests;

public sealed class IntakeTests : IAsyncDisposable
{
    private readonly RequestsApi api = new();

    public static TheoryData<string> InvalidIntake =>
    [
        """{"ticket":"Database."}""",
        """{"id":"","ticket":"Database."}""",
        """{"id":"R 42","ticket":"Database."}""",
        """{"id":"R_42","ticket":"Database."}""",
        """{"id":"R42/1","ticket":"Database."}""",
        """{"id":"R4é","ticket":"Database."}""",
        $$"""{"id":"{{new string('a', 65)}}","ticket":"Database."}""",
        """{"id":"R42"}""",
        """{"id":"R42","ticket":""}""",
        """{"id":"R42","ticket":"   "}""",
        $$"""{"id":"R42","ticket":"{{new string('t', 1001)}}"}""",
    ];

    [Theory]
    [MemberData(nameof(InvalidIntake))]
    public async Task Invalid_intake_is_rejected(string json)
    {
        using var response = await api.SendJsonAsync(HttpMethod.Post, "/requests", "maya", json);

        await Reply.ProblemAsync(response, HttpStatusCode.BadRequest, "invalid-intake");
    }

    [Fact]
    public async Task Intake_at_the_size_limits_is_accepted()
    {
        var id = new string('A', 63) + "-";
        var ticket = new string('t', 1000);

        using var response = await api.SendAsync(HttpMethod.Post, "/requests", "maya", new { id, ticket });

        var created = await Reply.CaseAsync(response, HttpStatusCode.Created);
        Assert.Equal(id, created.GetProperty("id").GetString());
        Assert.Equal(ticket, created.GetProperty("ticket").GetString());
    }

    [Fact]
    public async Task Create_returns_201_with_the_location_and_the_new_case()
    {
        using var response = await api.SendAsync(HttpMethod.Post, "/requests", "maya",
            new { id = "R42", ticket = RequestsApi.Ticket });

        var created = await Reply.CaseAsync(response, HttpStatusCode.Created);
        Assert.Equal("/requests/R42", response.Headers.Location?.OriginalString);
        Assert.Equal("R42", created.GetProperty("id").GetString());
        Assert.Equal(RequestsApi.Ticket, created.GetProperty("ticket").GetString());
        Assert.Equal("awaiting-terms", created.GetProperty("state").GetString());
        Assert.Equal(0, created.GetProperty("revision").GetInt32());
        Assert.Equal(JsonValueKind.Null, created.GetProperty("days").ValueKind);
        Assert.Equal(JsonValueKind.Null, created.GetProperty("decisionId").ValueKind);
        Assert.Equal(JsonValueKind.Null, created.GetProperty("operationId").ValueKind);
    }

    [Fact]
    public async Task Duplicate_intake_with_the_same_ticket_returns_200_with_the_saved_case()
    {
        var created = await api.PendingAsync();

        using var response = await api.SendAsync(HttpMethod.Post, "/requests", "maya",
            new { id = "R42", ticket = RequestsApi.Ticket });

        var repeated = await Reply.CaseAsync(response, HttpStatusCode.OK);
        Assert.Null(response.Headers.Location);
        Assert.Equal(created.GetRawText(), repeated.GetRawText());
    }

    [Fact]
    public async Task Intake_with_a_changed_ticket_under_the_same_id_conflicts()
    {
        await api.PendingAsync();

        using var response = await api.SendAsync(HttpMethod.Post, "/requests", "maya",
            new { id = "R42", ticket = "A different request." });

        await Reply.ProblemAsync(response, HttpStatusCode.Conflict, "request-changed");
        Assert.Equal(RequestsApi.Ticket, (await api.ReadAsync()).GetProperty("ticket").GetString());
    }

    [Fact]
    public async Task Intake_by_another_user_under_a_taken_id_is_hidden()
    {
        await api.PendingAsync();

        using var response = await api.SendAsync(HttpMethod.Post, "/requests", "priya",
            new { id = "R42", ticket = RequestsApi.Ticket });

        await Reply.ProblemAsync(response, HttpStatusCode.NotFound, "request-not-found");
    }

    [Theory]
    [InlineData("maya")]
    [InlineData("priya")]
    public async Task Read_returns_the_case_to_the_requester_and_the_reviewer(string actor)
    {
        var pending = await api.PendingAsync(7);

        var read = await api.ReadAsync(actor);

        Assert.Equal(pending.GetRawText(), read.GetRawText());
        Assert.Equal("pending-review", read.GetProperty("state").GetString());
    }

    [Fact]
    public async Task Read_hides_the_case_from_another_tenant()
    {
        await api.PendingAsync(7);

        using var response = await api.SendAsync(HttpMethod.Get, "/requests/R42", "other-reviewer");

        await Reply.ProblemAsync(response, HttpStatusCode.NotFound, "request-not-found");
    }

    public ValueTask DisposeAsync() => api.DisposeAsync();
}
