using System.Data.Common;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using ServiceMind.Fulfilment.Domain;
using ServiceMind.Fulfilment.Persistence;
using ServiceMind.Requests.Contracts;
using Sinew.Store.PostgreSql;

namespace ServiceMind.Fulfilment.Tests;

/// <summary>
/// The Fulfilment scenarios on one engine: accepting the instruction, the start gate, lost replies, the attempt limit,
/// cancellation in either order, a late success, the release instruction, expiry, leases and the resource outcomes
/// staged for Requests.
/// </summary>
public abstract class FulfilmentTests : IAsyncLifetime
{
    protected static readonly FulfilRequestV1 Instruction = new("R42", 2, "7f3a9c0d2b4e4f6a8c1d3e5f7a9b0c2d", "onboarding", 3);

    private Engine engine = null!;

    internal FulfilmentHost Host { get; private set; } = null!;

    internal Engine Storage => engine;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private static string Operation(string kind) => TaskRules.OperationFor(Instruction.OperationId, kind);

    private async Task<IReadOnlyList<Staged>> MessagesAsync(string type) =>
        [.. (await engine.MessagesAsync(Token)).Where(message => message.Type == type)];

    private async Task<ReleaseResourceV1> ReleaseOfAsync(string kind)
    {
        var task = await Host.TaskAsync(kind);
        return new ReleaseResourceV1("R42", task.OperationId, task.Reference!, ReleaseKeys.For(task.OperationId));
    }

    public async ValueTask InitializeAsync()
    {
        engine = await CreateEngineAsync(Token);
        Host = await FulfilmentHost.StartAsync(engine, Token);
    }

    public async ValueTask DisposeAsync()
    {
        await Host.DisposeAsync();
        await engine.DisposeAsync();
    }

    protected abstract Task<Engine> CreateEngineAsync(CancellationToken ct);

    [Fact]
    public async Task The_instruction_creates_five_tasks_with_their_own_operations_once()
    {
        await Host.DeliverAsync(Instruction);
        await Host.DeliverAsync(Instruction);

        var job = await Host.JobAsync();
        Assert.Equal(Instruction.OperationId, job.OperationId);
        Assert.Equal(["repository", "database", "tools", "workspace", "training"], job.Tasks.Select(task => task.Kind));
        Assert.All(job.Tasks, task =>
        {
            Assert.Equal("queued", task.State);
            Assert.Matches("^[a-f0-9]{32}$", task.OperationId);
            Assert.Equal(TaskRules.OperationFor(Instruction.OperationId, task.Kind), task.OperationId);
        });
        Assert.Equal(5, job.Tasks.Select(task => task.OperationId).Distinct().Count());
        Assert.Equal([true, false, false, true, false], job.Tasks.Select(task => task.NeedsTraining));
    }

    [Fact]
    public async Task An_instruction_from_another_caller_is_refused()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Host.DeliverAsync(Instruction, new Delivery("inventory", "timeline")));
        Assert.Null(await Host.Services.GetRequiredService<Contracts.IFulfilmentReader>()
            .ReadJobAsync("inventory", "R42", Token));
    }

    [Fact]
    public async Task Work_waits_for_approval_and_for_training_then_runs()
    {
        Host.Requests.Approved = false;
        await Host.DeliverAsync(Instruction);
        await Host.DrainAsync();
        Assert.All((await Host.StatesAsync()).Values, state => Assert.Equal("queued", state));
        Assert.Equal(0, Host.Provider.Applies);

        Host.Requests.Approved = true;
        Host.Time.Advance(TimeSpan.FromSeconds(2));
        await Host.DrainAsync();
        Assert.Equal(new Dictionary<string, string>
        {
            ["repository"] = "waiting-training", ["database"] = "ready", ["tools"] = "ready",
            ["workspace"] = "waiting-training", ["training"] = "ready"
        }, await Host.StatesAsync());

        Host.Requests.TrainingCurrent = true;
        Host.Time.Advance(TimeSpan.FromSeconds(2));
        await Host.DrainAsync();
        Assert.All((await Host.StatesAsync()).Values, state => Assert.Equal("ready", state));
        Assert.Equal(5, Host.Provider.Applies);
        Assert.Equal(Enumerable.Repeat("TaskOutcome", 5), await Host.ActivitiesAsync());
    }

    [Fact]
    public async Task Each_provider_result_stages_one_provisioned_outcome_for_Requests()
    {
        Host.Requests.TrainingCurrent = true;
        await Host.DeliverAsync(Instruction);
        await Host.DrainAsync();

        var outcomes = await MessagesAsync("fulfilment.resource-provisioned");
        Assert.Equal(5, outcomes.Count);
        var database = outcomes.Single(item => item.Payload.GetProperty("task").GetString() == "database");
        Assert.Equal("provisioned-" + Operation("database"), database.Id);
        Assert.Equal(Operation("database"), database.Payload.GetProperty("operationId").GetString());
        Assert.Equal(2, database.Payload.GetProperty("revision").GetInt32());
        Assert.Equal((await Host.TaskAsync("database")).Reference, database.Payload.GetProperty("reference").GetString());
        Assert.True(database.Payload.GetProperty("attributable").GetBoolean());
        var repository = outcomes.Single(item => item.Payload.GetProperty("task").GetString() == "repository");
        Assert.False(repository.Payload.GetProperty("attributable").GetBoolean());
    }

    [Fact]
    public async Task A_provider_result_and_its_outcome_commit_together()
    {
        Host.Requests.TrainingCurrent = true;
        await Host.DeliverAsync(Instruction);
        // Something already holds the database outcome's message ID, so staging it fails and must take the result with it.
        var outbox = Host.Services.GetRequiredService<FulfilmentOutbox>();
        var now = Host.Time.GetUtcNow();
        var job = new JobRecord("inventory", "R42", Instruction.OperationId, 2, "maya", false, false, 3, now, null);
        var task = new TaskRecord("inventory", "R42", "database", Operation("database"), TaskStates.Running, null, false,
            null, false, 1, now, null);
        await engine.StageAsync(transaction => outbox.StageAsync(transaction, job, task,
            new TaskTransition(TaskStates.Ready, null, "elsewhere", true, now, null, null, null,
                ResourceOutcome.Provisioned), Token), Token);

        await Assert.ThrowsAnyAsync<DbException>(() => Host.DrainAsync());

        Assert.Equal("running", (await Host.TaskAsync("database")).State);
        Assert.Null((await Host.TaskAsync("database")).Reference);
        var staged = await MessagesAsync("fulfilment.resource-provisioned");
        Assert.Single(staged, item => item.Payload.GetProperty("task").GetString() == "database");
        Assert.Equal("elsewhere", staged.Single(item => item.Payload.GetProperty("task").GetString() == "database")
            .Payload.GetProperty("reference").GetString());
    }

    [Fact]
    public async Task A_lost_reply_is_recovered_by_looking_the_operation_up()
    {
        Host.Requests.TrainingCurrent = true;
        Host.Provider.LoseNextReply = true;
        await Host.DeliverAsync(Instruction);

        await Host.DrainAsync();
        Assert.Equal("uncertain", (await Host.StatesAsync())["repository"]);
        Host.Time.Advance(TimeSpan.FromSeconds(2));
        await Host.DrainAsync();

        Assert.All((await Host.StatesAsync()).Values, state => Assert.Equal("ready", state));
        Assert.Equal(5, Host.Provider.Applies);
        var activities = await Host.ActivitiesAsync();
        Assert.Equal("ProviderReplyLost", activities[0]);
        Assert.Equal(5, activities.Count(activity => activity == "TaskOutcome"));
        Assert.Equal(5, (await MessagesAsync("fulfilment.resource-provisioned")).Count);
    }

    [Fact]
    public async Task A_task_that_keeps_failing_stops_and_needs_attention()
    {
        Host.Requests.TrainingCurrent = true;
        Host.Provider.Broken.Add("repository");
        await Host.DeliverAsync(Instruction);

        for (var round = 0; round < 4; round++)
        {
            await Host.DrainAsync();
            Host.Time.Advance(TimeSpan.FromMinutes(1));
        }

        var repository = (await Host.JobAsync()).Tasks.Single(task => task.Kind == "repository");
        Assert.Equal(("needs-attention", 3), (repository.State, repository.Attempts));
        var activities = await Host.ActivitiesAsync();
        Assert.Equal(1, activities.Count(activity => activity == "ProviderUncertain"));
        Assert.Equal(1, activities.Count(activity => activity == "NeedsAttention"));
    }

    [Fact]
    public async Task Cancellation_preserves_shared_access_and_created_resources_wait_for_Requests_to_release_them()
    {
        Host.Requests.TrainingCurrent = true;
        await Host.DeliverAsync(Instruction);
        await Host.DrainAsync();

        var cancel = new CancelOperationV1("R42", 2, Instruction.OperationId, Host.Time.GetUtcNow());
        await Host.DeliverAsync(cancel);
        await Host.DeliverAsync(cancel);
        await Host.DrainAsync();
        Assert.Equal(new Dictionary<string, string>
        {
            ["repository"] = "preserved", ["database"] = "ready", ["tools"] = "ready", ["workspace"] = "ready",
            ["training"] = "preserved"
        }, await Host.StatesAsync());
        Assert.Equal(0, Host.Provider.Releases);

        foreach (var kind in new[] { "database", "tools", "workspace" })
            await Host.DeliverAsync(await ReleaseOfAsync(kind));
        await Host.DrainAsync();
        Assert.Equal(["preserved", "released", "released", "released", "preserved"], (await Host.StatesAsync()).Values);
        Assert.True((await Host.JobAsync()).Cancelled);
        Assert.Equal(3, (await Host.ActivitiesAsync()).Count(activity => activity == "ResourceReleased"));
        var released = await MessagesAsync("fulfilment.resource-released");
        Assert.Equal(3, released.Count);
        Assert.All(released, item =>
        {
            var operation = item.Payload.GetProperty("operationId").GetString()!;
            Assert.Equal("released-" + operation, item.Id);
            Assert.Equal(ReleaseKeys.For(operation), item.Payload.GetProperty("releaseKey").GetString());
            Assert.Equal("released", item.Payload.GetProperty("outcome").GetString());
        });
    }

    [Fact]
    public async Task Cancellation_before_work_cancels_unstarted_tasks_and_keeps_what_reached_the_provider()
    {
        await Host.DeliverAsync(Instruction);
        await Host.DrainAsync();
        await Host.DeliverAsync(new CancelOperationV1("R42", 2, Instruction.OperationId, Host.Time.GetUtcNow()));

        // Waiting tasks were cancelled; created resources stay until Requests asks for them; shared ones are preserved.
        Assert.Equal(new Dictionary<string, string>
        {
            ["repository"] = "cancelled", ["database"] = "ready", ["tools"] = "ready",
            ["workspace"] = "cancelled", ["training"] = "preserved"
        }, await Host.StatesAsync());
    }

    [Fact]
    public async Task A_success_after_cancellation_is_reported_retained_and_released_once()
    {
        Host.Requests.TrainingCurrent = true;
        var cancel = new CancelOperationV1("R42", 2, Instruction.OperationId, Host.Time.GetUtcNow());
        Host.Provider.DuringApply = work => work.Task.Kind == "database" ? Host.DeliverAsync(cancel) : Task.CompletedTask;
        await Host.DeliverAsync(Instruction);
        await Host.DrainAsync();

        var database = await Host.TaskAsync("database");
        Assert.Equal("released", database.State);
        var provisioned = (await MessagesAsync("fulfilment.resource-provisioned"))
            .Single(item => item.Payload.GetProperty("task").GetString() == "database");
        Assert.Equal(database.Reference, provisioned.Payload.GetProperty("reference").GetString());
        Assert.True(provisioned.Payload.GetProperty("attributable").GetBoolean());

        // Requests, seeing the cancellation won, asks for the same release under the same key: nothing more happens.
        await Host.DeliverAsync(await ReleaseOfAsync("database"));
        await Host.DrainAsync();
        Assert.Equal(1, Host.Provider.Releases);
        Assert.Single(await MessagesAsync("fulfilment.resource-released"));
    }

    [Fact]
    public async Task A_release_must_match_the_operation_and_the_reference()
    {
        Host.Requests.TrainingCurrent = true;
        await Host.DeliverAsync(Instruction);
        await Host.DrainAsync();
        var release = await ReleaseOfAsync("database");

        await Host.DeliverAsync(release with { Reference = "database-999" });
        await Host.DeliverAsync(release with { OperationId = Operation("tools"), ReleaseKey = ReleaseKeys.For(Operation("tools")) });
        await Host.DeliverAsync(release with { ReleaseKey = "release-elsewhere" });
        await Host.DeliverAsync(release with { RequestId = "R43" });
        await Host.DeliverAsync(await ReleaseOfAsync("repository"));
        await Host.DrainAsync();
        Assert.All((await Host.StatesAsync()).Values, state => Assert.Equal("ready", state));
        Assert.Equal(0, Host.Provider.Releases);

        await Host.DeliverAsync(release);
        await Host.DeliverAsync(release);
        await Host.DrainAsync();
        await Host.DeliverAsync(release);
        await Host.DrainAsync();
        Assert.Equal("released", (await Host.TaskAsync("database")).State);
        Assert.Equal(1, Host.Provider.Releases);
        Assert.Single(await MessagesAsync("fulfilment.resource-released"));
    }

    [Fact]
    public async Task A_cancellation_that_overtakes_the_instruction_leaves_every_task_cancelled()
    {
        await Host.DeliverAsync(new CancelOperationV1("R42", 2, Instruction.OperationId, Host.Time.GetUtcNow()));
        Assert.Null(await Host.Services.GetRequiredService<Contracts.IFulfilmentReader>()
            .ReadJobAsync("inventory", "R42", Token));

        await Host.DeliverAsync(Instruction);
        await Host.DrainAsync();

        Assert.All((await Host.StatesAsync()).Values, state => Assert.Equal("cancelled", state));
        Assert.Equal(0, Host.Provider.Applies);
    }

    [Fact]
    public async Task A_created_database_expires_after_the_approved_days_and_is_released()
    {
        Host.Requests.TrainingCurrent = true;
        await Host.DeliverAsync(Instruction);
        await Host.DrainAsync();

        Host.Time.Advance(TimeSpan.FromDays(3));
        await Host.DrainAsync();

        Assert.Equal("released", (await Host.StatesAsync())["database"]);
        var activities = await Host.ActivitiesAsync();
        Assert.Equal(["DatabaseExpired", "ResourceReleased"], activities.Skip(5));
        var released = Assert.Single(await MessagesAsync("fulfilment.resource-released"));
        Assert.Equal(ReleaseKeys.For(Operation("database")), released.Payload.GetProperty("releaseKey").GetString());
    }

    [Fact]
    public async Task An_operator_can_bring_the_expiry_forward()
    {
        Host.Requests.TrainingCurrent = true;
        await Host.DeliverAsync(Instruction);
        await Host.DrainAsync();
        var operations = Host.Services.GetRequiredService<FulfilmentOperations>();

        Assert.True(await operations.AdvanceDatabaseExpiryAsync("inventory", "R42", Token));
        await Host.DrainAsync();

        Assert.Equal("released", (await Host.StatesAsync())["database"]);
        Assert.False(await operations.AdvanceDatabaseExpiryAsync("inventory", "R42", Token));
    }

    [Fact]
    public async Task A_leased_task_is_not_leased_twice_and_a_lost_lease_cannot_settle_it()
    {
        await Host.DeliverAsync(Instruction);
        var store = Host.Services.GetRequiredService<Persistence.IFulfilmentStore>();
        var now = Host.Time.GetUtcNow();

        var first = await store.TryLeaseAsync("first", now, now.AddMinutes(2), Token);
        var second = await store.TryLeaseAsync("second", now, now.AddMinutes(2), Token);
        Assert.NotEqual(first!.Task.Operation, second!.Task.Operation);

        var later = now.AddMinutes(3);
        var taken = await store.TryLeaseAsync("third", later, later.AddMinutes(2), Token);
        Assert.Equal(first.Task.Operation, taken!.Task.Operation);
        Assert.False(await store.CompleteAsync(first, new TaskOutcome.Provider(null), later, Token));
        Assert.True(await store.CompleteAsync(taken, new TaskOutcome.Deferred(later), later, Token));
    }
}

public sealed class SqliteFulfilmentTests : FulfilmentTests
{
    protected override Task<Engine> CreateEngineAsync(CancellationToken ct) => Task.FromResult<Engine>(new SqliteEngine());
}

[Collection(PostgresCollection.Name)]
public sealed class PostgreSqlFulfilmentTests(PostgresContainer postgres) : FulfilmentTests
{
    protected override async Task<Engine> CreateEngineAsync(CancellationToken ct) =>
        new PostgreSqlEngine(await postgres.CreateDatabaseAsync(ct));

    [Fact]
    public async Task The_instruction_commits_or_rolls_back_with_the_delivery_transaction()
    {
        var engine = (PostgreSqlEngine)Storage;
        var token = TestContext.Current.CancellationToken;
        var store = new PostgreSqlMessageStore(engine.DataSource, Host.Time, new PostgreSqlStoreOptions());
        await using (var connection = await engine.DataSource.OpenConnectionAsync(token))
        {
            await using var transaction = await connection.BeginTransactionAsync(token);
            await Host.DeliverAsync(new FulfilRequestV1("R42", 2, "0123456789abcdef0123456789abcdef", "onboarding", 3),
                store.Join(connection, transaction));
            await transaction.RollbackAsync(token);
        }

        Assert.Null(await Host.Services.GetRequiredService<Contracts.IFulfilmentReader>()
            .ReadJobAsync("inventory", "R42", token));
        await using var check = await engine.DataSource.OpenConnectionAsync(token);
        await using var count = new NpgsqlCommand("SELECT count(*) FROM fulfilment.tasks;", check);
        Assert.Equal(0L, await count.ExecuteScalarAsync(token));
    }

    [Fact]
    public async Task A_release_instruction_commits_or_rolls_back_with_the_delivery_transaction()
    {
        var engine = (PostgreSqlEngine)Storage;
        var token = TestContext.Current.CancellationToken;
        Host.Requests.TrainingCurrent = true;
        await Host.DeliverAsync(Instruction);
        await Host.DrainAsync();
        var database = await Host.TaskAsync("database");
        var store = new PostgreSqlMessageStore(engine.DataSource, Host.Time, new PostgreSqlStoreOptions());
        await using (var connection = await engine.DataSource.OpenConnectionAsync(token))
        {
            await using var transaction = await connection.BeginTransactionAsync(token);
            await Host.DeliverAsync(new ReleaseResourceV1("R42", database.OperationId, database.Reference!,
                ReleaseKeys.For(database.OperationId)), store.Join(connection, transaction));
            await transaction.RollbackAsync(token);
        }

        Assert.Equal("ready", (await Host.TaskAsync("database")).State);
    }
}
