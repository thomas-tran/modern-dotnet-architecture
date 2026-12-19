using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace ServiceMind.Onboarding.ParityTests;

/// <summary>
/// The ROADMAP parity scenarios, run in order against one demo host. Each step records one normalised line: status
/// code, state, revision, terms, decision and operation identifiers as aliases (D1, O1...), progress, task states and
/// the kinds of message the operator ledger shows as staged for the case. Aliases make identifier stability visible
/// without recording random values.
/// </summary>
internal sealed class ParityScenarios(DemoHost host, CancellationToken ct)
{
    private const string MayaTicket = "I need the Inventory API and a development database for one week.";
    private const string DanielTicket = "Contractor access to the Inventory API for three days.";
    private readonly List<string> lines = [];
    private readonly Dictionary<string, string> aliases = [];

    public async Task<IReadOnlyList<string>> RunAsync()
    {
        await ControlsAsync(relay: true, provider: true);
        await IntakeAsync();
        await TermsAsync();
        await ApprovalAsync();
        await CancellationBeforeApprovalAsync();
        await CancellationAfterApprovalAsync();
        await AgentGrantAsync();
        await EvidenceAsync();
        await FulfilmentAsync();
        return lines;
    }

    private async Task IntakeAsync()
    {
        Add("intake.anonymous-list", await Call(null, HttpMethod.Get, "/api/plans"));
        Add("intake.create", await Submit("maya", "P21", MayaTicket));
        Add("intake.repeat", await Submit("maya", "P21", MayaTicket));
        Add("intake.changed-ticket", await Submit("maya", "P21", "A different request."));
        Add("intake.other-owner", await Submit("daniel", "P21", MayaTicket));
        Add("intake.invalid-id", await Submit("maya", "bad id!", MayaTicket));
        Add("intake.long-ticket", await Submit("maya", "P29", new string('x', 1001)));
        Add("intake.reviewer-submits", await Submit("priya", "P29", MayaTicket));
        Add("intake.agent-submits", await Submit("assistant", "P29", MayaTicket));
        foreach (var actor in new[] { "maya", "daniel", "priya", "other-reviewer", "oliver", "assistant" })
            Add($"intake.read-as-{actor}", await Read(actor, "P21"));
        foreach (var actor in new[] { "maya", "daniel", "priya", "oliver" })
            Add($"intake.list-as-{actor}", await ListAsync(actor));
    }

    private async Task TermsAsync()
    {
        Add("terms.create", await Submit("maya", "P22", MayaTicket));
        Add("terms.zero-days", await Terms("maya", "P22", 0, 0, false));
        Add("terms.eight-days", await Terms("maya", "P22", 0, 8, false));
        Add("terms.reuse-five-days", await Terms("maya", "P22", 0, 5, true));
        Add("terms.reuse-three-days", await Terms("maya", "P22", 0, 3, true));
        Add("terms.unchanged", await Terms("maya", "P22", 1, 3, true));
        Add("terms.stale", await Terms("maya", "P22", 0, 2, false));
        Add("terms.other-owner", await Terms("daniel", "P22", 1, 2, false));
        Add("terms.reviewer", await Terms("priya", "P22", 1, 2, false));
        Add("terms.agent", await Terms("assistant", "P22", 1, 2, false));
        Add("terms.daniel-create", await Submit("daniel", "P28", DanielTicket));
        Add("terms.daniel-reuse", await Terms("daniel", "P28", 0, 3, true));
        Add("terms.daniel-separate", await Terms("daniel", "P28", 0, 3, false));
    }

    private async Task ApprovalAsync()
    {
        await Submit("maya", "P23", MayaTicket);
        Add("approval.terms", await Terms("maya", "P23", 0, 3, false));
        Add("approval.owner", await Approve("maya", "P23", 1, "p23-owner"));
        Add("approval.agent", await Approve("assistant", "P23", 1, "p23-agent"));
        Add("approval.other-tenant", await Approve("other-reviewer", "P23", 1, "p23-other"));
        Add("approval.stale", await Approve("priya", "P23", 0, "p23-stale"));
        Add("approval.long-key", await Approve("priya", "P23", 1, new string('k', 129)));

        var race = await Task.WhenAll(Approve("priya", "P23", 1, "p23-race-a"), Approve("priya", "P23", 1, "p23-race-b"));
        Add("approval.race", string.Join(",", race.Select(reply => reply.Status).Order()));
        var (winner, loser) = race[0].Status == 200 ? ("p23-race-a", "p23-race-b") : ("p23-race-b", "p23-race-a");
        var first = race.Single(reply => reply.Status == 200);
        Add("approval.winner", Approval(first));
        Add("approval.replay-winner", Approval(await Approve("priya", "P23", 1, winner)));
        Add("approval.replay-loser", Approval(await Approve("priya", "P23", 1, loser)));
        Add("approval.key-other-revision", Approval(await Approve("priya", "P23", 0, winner)));
        Add("approval.new-key", Approval(await Approve("priya", "P23", 1, "p23-third")));
        Add("approval.read", await Read("maya", "P23"));
        Add("approval.read-again", await Read("priya", "P23"));
        Add("approval.ledger", await LedgerAsync("P23"));
        Add("approval.ledger-as-maya", (await Call("maya", HttpMethod.Get, "/api/operator/plans/P23/ledger")).Status.ToString());

        // The ROADMAP lists the retry key length as an accepted difference; this case shows it.
        await Submit("maya", "P30", MayaTicket);
        await Terms("maya", "P30", 0, 2, false);
        Add("approval.key-97-characters", Approval(await Approve("priya", "P30", 1, new string('q', 97))));
    }

    private async Task CancellationBeforeApprovalAsync()
    {
        await Submit("maya", "P24", MayaTicket);
        await Terms("maya", "P24", 0, 3, false);
        Add("cancel-before.stale", await Cancel("maya", "P24", 0));
        Add("cancel-before.other-owner", await Cancel("daniel", "P24", 1));
        Add("cancel-before.cancel", await Cancel("maya", "P24", 1));
        Add("cancel-before.repeat", await Cancel("maya", "P24", 1));
        Add("cancel-before.approve", Approval(await Approve("priya", "P24", 1, "p24-after-cancel")));
        Add("cancel-before.terms", await Terms("maya", "P24", 1, 2, false));
        Add("cancel-before.ledger", await LedgerAsync("P24"));
    }

    private async Task CancellationAfterApprovalAsync()
    {
        await Submit("maya", "P25", MayaTicket);
        await Terms("maya", "P25", 0, 3, false);
        Add("cancel-after.approve", Approval(await Approve("priya", "P25", 1, "p25-approve")));
        Add("cancel-after.stale", await Cancel("maya", "P25", 0));
        Add("cancel-after.cancel", await Cancel("maya", "P25", 1));
        Add("cancel-after.replay-approval", Approval(await Approve("priya", "P25", 1, "p25-approve")));
        Add("cancel-after.ledger", await LedgerAsync("P25"));
    }

    private async Task AgentGrantAsync()
    {
        await Submit("maya", "P26", MayaTicket);
        Add("grant.agent-before", await Read("assistant", "P26"));
        Add("grant.status-before", await Status("assistant", "P26"));
        Add("grant.enable", Body(await Grant("maya", "P26", true)));
        Add("grant.agent-read", AgentView(await Read("assistant", "P26")));
        Add("grant.status", AgentView(await Status("assistant", "P26")));
        Add("grant.status-as-user", (await Status("maya", "P26")).Status.ToString());
        Add("grant.agent-terms", await Terms("assistant", "P26", 0, 2, false));
        var stream = await host.FirstEventAsync("assistant", "/api/plans/P26/progress", ct);
        Add("grant.agent-stream", $"{stream.Status} {Normalise(stream.First)}");
        Add("grant.other-owner", Body(await Grant("daniel", "P26", true)));
        Add("grant.daniel-own-plan", Body(await Grant("daniel", "P28", true)));
        Add("grant.disable", Body(await Grant("maya", "P26", false)));
        Add("grant.agent-after-disable", await Read("assistant", "P26"));
        Add("grant.re-enable", Body(await Grant("maya", "P26", true)));
        await ExpireGrantAsync("P26");
        Add("grant.agent-after-expiry", await Read("assistant", "P26"));
        Add("grant.owner-view", await Read("maya", "P26"));
    }

    private async Task EvidenceAsync()
    {
        await Submit("daniel", "P27", DanielTicket);
        await Terms("daniel", "P27", 0, 3, false);
        Add("evidence.challenge-as-maya", Body(await Call("maya", HttpMethod.Post, "/api/plans/P27/evidence/challenge")));
        var old = await Call("daniel", HttpMethod.Post, "/api/plans/P27/evidence/challenge");
        Add("evidence.challenge", Challenge(old));
        Add("evidence.revise-terms", await Terms("daniel", "P27", 1, 2, false));
        // The challenge is looked up before the presentation is verified, so any bounded text shows the binding.
        // The demo presents once per process: its synthetic issuer cannot sign a second presentation.
        Add("evidence.verify-old-revision", Body(await Verify("daniel", "P27", old.Text("nonce")!,
            "not-a-presentation")));
        var current = await Call("daniel", HttpMethod.Post, "/api/plans/P27/evidence/challenge");
        Add("evidence.challenge-current", Challenge(current));
        var presentation = await Present("daniel", "P27", current.Text("nonce")!);
        Add("evidence.present-current", $"{presentation.Status} {presentation.Text("presentation")?.Length > 0}");
        Add("evidence.verify-as-maya", Body(await Verify("maya", "P27", current.Text("nonce")!,
            presentation.Text("presentation"))));
        var verified = await Verify("daniel", "P27", current.Text("nonce")!, presentation.Text("presentation"));
        Add("evidence.verify", Evidence(verified));
        Add("evidence.replay", Body(await Verify("daniel", "P27", current.Text("nonce")!,
            presentation.Text("presentation"))));
        Add("evidence.read", await Read("daniel", "P27"));
        Add("evidence.ledger", await LedgerAsync("P27"));
    }

    private async Task FulfilmentAsync()
    {
        Add("fulfilment.training-too-early", Body(await Call("oliver", HttpMethod.Post, "/api/plans/P23/training")));
        await ControlsAsync(relay: false, provider: false);
        Add("fulfilment.waiting-training", await WaitAsync("maya", "P23",
            plan => Progress(plan) == "waiting-training" && Ready(plan) == 3));
        Add("fulfilment.training-as-maya", Body(await Call("maya", HttpMethod.Post, "/api/plans/P23/training")));
        Add("fulfilment.training", Body(await Call("oliver", HttpMethod.Post, "/api/plans/P23/training")));
        Add("fulfilment.complete", await WaitAsync("maya", "P23", plan => Progress(plan) == "complete"));
        Add("fulfilment.cancelled-after-approval", await WaitAsync("maya", "P25",
            plan => Progress(plan) == "cancelled-settled"));
        Add("fulfilment.cancel", await Cancel("maya", "P23", 1));
        Add("fulfilment.cancelled", await WaitAsync("maya", "P23", plan => Progress(plan) == "cancelled-settled"));
        Add("fulfilment.ledger", await LedgerAsync("P23"));
        Add("fulfilment.ledger-cancelled-after-approval", await LedgerAsync("P25"));
    }

    private Task<Reply> Submit(string actor, string id, string ticket) =>
        Call(actor, HttpMethod.Post, "/api/plans", new { id, ticket });

    private Task<Reply> Read(string actor, string id) => Call(actor, HttpMethod.Get, $"/api/plans/{id}");

    private Task<Reply> Status(string actor, string id) =>
        Call(actor, HttpMethod.Post, "/api/assistant/status", new { planId = id });

    private Task<Reply> Terms(string actor, string id, int revision, int days, bool reuse) =>
        Call(actor, HttpMethod.Put, $"/api/plans/{id}/terms",
            new { expectedRevision = revision, days, reuseDatabase = reuse });

    private Task<Reply> Approve(string actor, string id, int revision, string? key) =>
        Call(actor, HttpMethod.Post, $"/api/plans/{id}/approval", new { expectedRevision = revision }, key);

    private Task<Reply> Cancel(string actor, string id, int revision) =>
        Call(actor, HttpMethod.Post, $"/api/plans/{id}/cancellation", new { expectedRevision = revision });

    private Task<Reply> Grant(string actor, string id, bool enabled) =>
        Call(actor, HttpMethod.Post, $"/api/plans/{id}/grant", new { enabled });

    private Task<Reply> Present(string actor, string id, string nonce) =>
        Call(actor, HttpMethod.Post, $"/api/plans/{id}/evidence/present", new { nonce });

    private Task<Reply> Verify(string actor, string id, string nonce, string? presentation) =>
        Call(actor, HttpMethod.Post, $"/api/plans/{id}/evidence/verify", new { nonce, presentation });

    private Task<Reply> Call(string? actor, HttpMethod method, string path, object? body = null, string? key = null) =>
        host.SendAsync(actor, method, path, body, key, ct);

    private async Task ControlsAsync(bool relay, bool provider)
    {
        var reply = await Call("oliver", HttpMethod.Put, "/api/operator/controls", new
        {
            pauseRelay = relay, pauseTimeline = false, pauseProvider = provider, loseNextReply = false,
            pauseAfterLostReply = false
        });
        if (reply.Status != 200) throw new InvalidOperationException($"Controls returned {reply.Status}.");
    }

    private async Task<string> ListAsync(string actor)
    {
        var reply = await Call(actor, HttpMethod.Get, "/api/plans");
        if (reply.Status != 200) return reply.Status.ToString();
        var ids = reply.Json.EnumerateArray().Select(plan => plan.GetProperty("id").GetString()).Order(StringComparer.Ordinal);
        return $"200 ids=[{string.Join(",", ids)}]";
    }

    private async Task<string> LedgerAsync(string id)
    {
        var reply = await Call("oliver", HttpMethod.Get, $"/api/operator/plans/{id}/ledger");
        if (reply.Status != 200) return reply.Status.ToString();
        var messages = reply.Json.GetProperty("caseLedger").GetProperty("outbox").EnumerateArray()
            .Select(row => (Id: row.GetProperty("id").GetString()!, Kind: row.GetProperty("kind").GetString()!))
            .Distinct()
            .GroupBy(row => row.Kind)
            .OrderBy(group => group.Key, StringComparer.Ordinal)
            .Select(group => $"{group.Key}x{group.Count()}");
        return $"200 staged=[{string.Join(",", messages)}]";
    }

    private async Task<string> WaitAsync(string actor, string id, Func<JsonElement, bool> until)
    {
        var deadline = DateTime.UtcNow.AddSeconds(45);
        Reply reply;
        do
        {
            reply = await Read(actor, id);
            if (reply.Status == 200 && until(reply.Json)) return Plan(reply);
            await Task.Delay(150, ct);
        } while (DateTime.UtcNow < deadline);
        throw new TimeoutException($"Timed out waiting for {id}. Last observation: {reply.Body}");
    }

    private async Task ExpireGrantAsync(string plan)
    {
        // Agent grants last ten minutes, so the test ends one through the Requests database that holds it.
        var requests = Path.Combine(host.Data, "requests.db");
        await using var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = requests, Pooling = false
        }.ToString());
        await connection.OpenAsync(ct);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE delegations SET expires_at='2000-01-01T00:00:00.0000000Z'
            WHERE request_id=$plan AND agent_id='assistant'
            """;
        command.Parameters.AddWithValue("$plan", plan);
        if (await command.ExecuteNonQueryAsync(ct) != 1) throw new InvalidOperationException("No grant to expire.");
    }

    private void Add(string key, Reply reply) => Add(key, Plan(reply));

    private void Add(string key, string observation) => lines.Add($"{key}: {observation}");

    private string Plan(Reply reply)
    {
        if (reply.Body is not { ValueKind: JsonValueKind.Object } plan || !plan.TryGetProperty("state", out _))
            return reply.Status.ToString();
        var parts = new List<string> { reply.Status.ToString(), $"state={plan.GetProperty("state").GetString()}" };
        parts.Add($"revision={plan.GetProperty("revision").GetRawText()}");
        if (plan.TryGetProperty("days", out var days)) parts.Add($"days={days.GetRawText()}");
        if (plan.TryGetProperty("reuseDatabase", out var reuse)) parts.Add($"reuse={reuse.GetRawText()}");
        if (plan.TryGetProperty("decision", out var decision)) parts.Add($"decision={Alias("D", decision)}");
        if (plan.TryGetProperty("contractor", out var contractor)) parts.Add($"contractor={contractor.GetRawText()}");
        if (plan.TryGetProperty("trainingCurrent", out var training)) parts.Add($"training={training.GetRawText()}");
        if (plan.TryGetProperty("assistantGrant", out var grant)) parts.Add($"grant={grant.GetRawText()}");
        if (plan.TryGetProperty("candidate", out var candidate) && candidate.ValueKind == JsonValueKind.Object)
            parts.Add($"candidate={candidate.GetProperty("days").GetRawText()}/{candidate.GetProperty("source").GetString()}");
        parts.Add($"progress={Progress(plan)}");
        parts.Add($"tasks=[{string.Join(",", Tasks(plan))}]");
        return string.Join(" ", parts);
    }

    private IEnumerable<string> Tasks(JsonElement plan) =>
        plan.GetProperty("tasks").EnumerateArray()
            .OrderBy(task => task.GetProperty("kind").GetString(), StringComparer.Ordinal)
            .Select(task =>
            {
                var text = $"{task.GetProperty("kind").GetString()}:{task.GetProperty("state").GetString()}";
                if (task.TryGetProperty("operation", out var operation)) text += $":{Alias("O", operation)}";
                if (task.TryGetProperty("reference", out var reference) && reference.ValueKind == JsonValueKind.String)
                    text += $":ref={Normalise(reference.GetString())}";
                if (task.TryGetProperty("attributable", out var attributable)) text += $":owned={attributable.GetRawText()}";
                return text;
            });

    private string Approval(Reply reply)
    {
        if (reply.Body is not { ValueKind: JsonValueKind.Object } body || !body.TryGetProperty("decisionId", out var id))
            return reply.Status.ToString();
        return $"{reply.Status} revision={body.GetProperty("revision").GetRawText()} decision={Alias("D", id)}";
    }

    private static string AgentView(Reply reply)
    {
        if (reply.Body is not { ValueKind: JsonValueKind.Object } body) return reply.Status.ToString();
        var names = body.EnumerateObject().Select(property => property.Name).Order(StringComparer.Ordinal);
        return $"{reply.Status} fields=[{string.Join(",", names)}] state={body.GetProperty("state").GetString()} " +
               $"progress={body.GetProperty("progress").GetString()}";
    }

    private static string Challenge(Reply reply) =>
        reply.Body is { ValueKind: JsonValueKind.Object } body && body.TryGetProperty("revision", out var revision)
            ? $"{reply.Status} revision={revision.GetRawText()} nonce-length={body.GetProperty("nonce").GetString()!.Length}"
            : reply.Status.ToString();

    private static string Evidence(Reply reply)
    {
        if (reply.Body is not { ValueKind: JsonValueKind.Object } body || !body.TryGetProperty("verified", out var verified))
            return reply.Status.ToString();
        var disclosed = body.GetProperty("disclosed").EnumerateArray().Select(item => item.GetString());
        return $"{reply.Status} revision={body.GetProperty("revision").GetRawText()} verified={verified.GetRawText()} " +
               $"course={body.GetProperty("course").GetString()} disclosed=[{string.Join(",", disclosed)}]";
    }

    /// <summary>Status code plus the body's shape for small replies: field names and non-identifier values.</summary>
    private static string Body(Reply reply)
    {
        if (reply.Body is not { ValueKind: JsonValueKind.Object } body) return reply.Status.ToString();
        if (body.TryGetProperty("reason", out _) || body.TryGetProperty("detail", out _)) return reply.Status.ToString();
        var fields = body.EnumerateObject()
            .Where(property => property.Value.ValueKind is JsonValueKind.True or JsonValueKind.False or JsonValueKind.Number)
            .Select(property => $"{property.Name}={property.Value.GetRawText()}")
            .Order(StringComparer.Ordinal);
        return $"{reply.Status} {string.Join(" ", fields)}".TrimEnd();
    }

    private string Alias(string prefix, JsonElement value)
    {
        if (value.ValueKind != JsonValueKind.String) return "none";
        var text = value.GetString()!;
        if (!aliases.TryGetValue(text, out var alias))
            aliases[text] = alias = $"{prefix}{aliases.Count(pair => pair.Value.StartsWith(prefix, StringComparison.Ordinal)) + 1}";
        return alias;
    }

    private static string Normalise(string? text) =>
        text is null ? "none" : System.Text.RegularExpressions.Regex.Replace(text,
            "[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}|[0-9a-f]{32}", "<id>");

    private static string Progress(JsonElement plan) => plan.GetProperty("progress").GetString()!;

    private static int Ready(JsonElement plan) =>
        plan.GetProperty("tasks").EnumerateArray().Count(task => task.GetProperty("state").GetString() == "ready");
}
