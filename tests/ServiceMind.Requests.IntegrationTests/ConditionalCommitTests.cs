using ServiceMind.Requests.Features;
using Sinew;

namespace ServiceMind.Requests.IntegrationTests;

/// <summary>
/// The guarantees of Chapters 9, 11 and 12 against a real engine: one conditional commit per revision, a decision and
/// its messages that commit or roll back together, and retry receipts that survive a lost reply. Each engine runs the
/// same tests through the module's handlers.
/// </summary>
public abstract class ConditionalCommitTests : IAsyncLifetime
{
    private const string FulfilRequest = "requests.fulfil-request";
    private const string RequestApproved = "requests.request-approved";
    private const string CancelOperation = "requests.cancel-operation";

    private Engine engine = null!;
    private RequestsModuleHost module = null!;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    internal Engine Storage => engine;

    internal RequestsModuleHost Module => module;

    public async ValueTask InitializeAsync()
    {
        engine = await CreateEngineAsync(Token);
        module = await RequestsModuleHost.StartAsync(engine.Configure, Token);
    }

    public async ValueTask DisposeAsync()
    {
        await module.DisposeAsync();
        await engine.DisposeAsync();
    }

    protected abstract Task<Engine> CreateEngineAsync(CancellationToken ct);

    [Fact]
    public async Task Competing_approvals_of_one_revision_commit_exactly_one_decision()
    {
        await module.PendingAsync("R42");

        var results = await RaceAsync(8, _ => Approve("R42", 2));

        var winner = RequestsModuleHost.Saved(Assert.Single(results, result => result.Value is RequestOutcome.Saved));
        Assert.All(results.Where(result => result.Value is not RequestOutcome.Saved), RequestsModuleHost.Changed);
        Assert.Equal("approved", winner.State);
        var committed = await engine.ReadAsync("R42", Token);
        Assert.Equal(("approved", 2, 1, 0), (committed.State, committed.Revision, committed.Decisions, committed.Receipts));
        Assert.Equal([FulfilRequest, RequestApproved], committed.Outbox);
    }

    [Fact]
    public async Task Competing_retries_with_one_key_all_return_the_one_decision()
    {
        await module.PendingAsync("R42");

        var results = await RaceAsync(8, _ => Approve("R42", 2, "approve-r42"));

        var decisions = results.Select(RequestsModuleHost.Saved).Select(view => view.DecisionId).Distinct().ToArray();
        Assert.Single(decisions);
        var committed = await engine.ReadAsync("R42", Token);
        Assert.Equal((1, 1), (committed.Decisions, committed.Receipts));
        Assert.Equal([FulfilRequest, RequestApproved], committed.Outbox);
    }

    [Fact]
    public async Task A_retry_after_a_lost_reply_returns_the_same_receipt()
    {
        await module.PendingAsync("R42");
        // The first reply is lost: the approval committed, but the caller never read the result.
        _ = await Approve("R42", 2, "approve-r42");

        var retried = RequestsModuleHost.Saved(await Approve("R42", 2, "approve-r42"));
        var again = RequestsModuleHost.Saved(await Approve("R42", 2, "approve-r42"));

        Assert.Equal(retried, again);
        Assert.Equal("approved", retried.State);
        var committed = await engine.ReadAsync("R42", Token);
        Assert.Equal((1, 1, 2), (committed.Decisions, committed.Receipts, committed.Outbox.Count));
    }

    [Fact]
    public async Task A_failure_after_staging_leaves_neither_the_decision_nor_the_messages()
    {
        await module.PendingAsync("R42");
        await engine.FailReceiptsAsync(Token);

        var failure = await Approve("R42", 2, "approve-r42");

        Assert.Equal(FailureKind.Error, failure.Failure);
        var committed = await engine.ReadAsync("R42", Token);
        Assert.Equal(("pending-review", 2, 0, 0), (committed.State, committed.Revision, committed.Decisions,
            committed.Receipts));
        Assert.Empty(committed.Outbox);
    }

    [Fact]
    public async Task A_failure_staging_the_second_message_rolls_back_the_first()
    {
        await module.PendingAsync("R42");
        await engine.FailStagingAsync(RequestApproved, Token);

        var failure = await Approve("R42", 2);

        Assert.Equal(FailureKind.Error, failure.Failure);
        var committed = await engine.ReadAsync("R42", Token);
        Assert.Equal(("pending-review", 0), (committed.State, committed.Decisions));
        Assert.Empty(committed.Outbox);
    }

    [Fact]
    public async Task An_approval_racing_new_terms_commits_against_one_revision_only()
    {
        for (var round = 0; round < 5; round++)
        {
            var id = $"R{round}";
            await module.PendingAsync(id);

            var results = await RaceAsync(2, index => index == 0
                ? Approve(id, 2)
                : module.SendAsync(Actors.Maya, new ConfirmTerms(id, 2, 5)));

            var committed = await engine.ReadAsync(id, Token);
            if (results[0].Value is RequestOutcome.Saved)
            {
                RequestsModuleHost.Changed(results[1]);
                Assert.Equal(("approved", 2, 1), (committed.State, committed.Revision, committed.Decisions));
            }
            else
            {
                RequestsModuleHost.Changed(results[0]);
                RequestsModuleHost.Saved(results[1]);
                Assert.Equal(("pending-review", 3, 0), (committed.State, committed.Revision, committed.Decisions));
            }
        }
    }

    [Fact]
    public async Task A_cancellation_racing_an_approval_never_strands_the_operation()
    {
        for (var round = 0; round < 5; round++)
        {
            var id = $"R{round}";
            await module.PendingAsync(id);

            var results = await RaceAsync(2, index => index == 0
                ? Approve(id, 2)
                : module.SendAsync(Actors.Maya, new CancelRequest(id, 2)));

            RequestsModuleHost.Saved(results[1]);
            var committed = await engine.ReadAsync(id, Token);
            Assert.Equal("cancelled", committed.State);
            if (committed.Decisions == 1)
                Assert.Equal([FulfilRequest, RequestApproved, CancelOperation], committed.Outbox);
            else
                Assert.Empty(committed.Outbox);
        }
    }

    private Task<DispatchResult<RequestOutcome>> Approve(string id, int expected, string? retryKey = null) =>
        module.SendAsync(Actors.Priya, new ApproveRequest(id, expected, retryKey));

    private static async Task<DispatchResult<RequestOutcome>[]> RaceAsync(int callers,
        Func<int, Task<DispatchResult<RequestOutcome>>> call)
    {
        using var start = new Barrier(callers);
        return await Task.WhenAll(Enumerable.Range(0, callers).Select(index => Task.Run(async () =>
        {
            start.SignalAndWait(Token);
            return await call(index);
        }, Token)));
    }
}

/// <summary>The conditional-commit tests against a SQLite file: no Docker needed.</summary>
public sealed class SqliteConditionalCommitTests : ConditionalCommitTests
{
    protected override Task<Engine> CreateEngineAsync(CancellationToken ct) => Task.FromResult<Engine>(new SqliteEngine());
}

/// <summary>The conditional-commit tests against PostgreSQL in Testcontainers, with Sinew's PostgreSQL outbox.</summary>
[Collection(PostgresCollection.Name)]
public sealed class PostgreSqlConditionalCommitTests(PostgresContainer postgres) : ConditionalCommitTests
{
    protected override async Task<Engine> CreateEngineAsync(CancellationToken ct) =>
        new PostgreSqlEngine(await postgres.CreateDatabaseAsync(ct));

    [Fact]
    public async Task Staged_rows_land_in_the_Sinew_outbox_with_their_routing_and_a_commit_sequence()
    {
        await Module.PendingAsync("R42");
        RequestsModuleHost.Saved(await Module.SendAsync(Actors.Priya, new ApproveRequest("R42", 2)));

        var rows = await ((PostgreSqlEngine)Storage).ScalarAsync<string>("""
            SELECT string_agg(message_type || '>' || destination || ' tenant=' || tenant || ' key=' || ordering_key
                || ' sequenced=' || (sequence IS NOT NULL)::text || ' status=' || status, ' | ' ORDER BY sequence)
            FROM sinew.outbox;
            """, TestContext.Current.CancellationToken);

        Assert.Equal(
            "requests.fulfil-request>fulfilment tenant=inventory key=R42 sequenced=true status=0 | " +
            "requests.request-approved>approvals tenant=inventory key=R42 sequenced=true status=0",
            rows);
    }
}
