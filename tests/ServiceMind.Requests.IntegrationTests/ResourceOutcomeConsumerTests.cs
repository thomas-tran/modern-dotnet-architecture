using System.Security.Claims;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using ServiceMind.Fulfilment.Contracts;
using ServiceMind.Requests.Features;
using Sinew;
using Sinew.Messaging;
using Sinew.Store.PostgreSql;

namespace ServiceMind.Requests.IntegrationTests;

/// <summary>
/// The <c>requests</c> consumer of resource outcomes against PostgreSQL. Each delivery runs as Sinew's consumer host
/// runs it: the inbox record is written in a store transaction, the handler joins that transaction, and the host then
/// commits or rolls back. The inbox record and the consumer's effect must commit together or not at all.
/// </summary>
[Collection(PostgresCollection.Name)]
public sealed class PostgreSqlResourceOutcomeTests(PostgresContainer postgres) : IAsyncLifetime
{
    private sealed record ConsumerCaller : ICallerContext
    {
        public CallerKind Kind => CallerKind.Workload;

        public string? Tenant => "inventory";

        public string? UserId => null;

        public string? ServiceId => "consumer:requests";

        public DateTimeOffset? Deadline => null;

        public string? ActingFor => null;

        public IReadOnlyList<Claim> Claims => [];
    }

    private NpgsqlDataSource data = null!;
    private PostgreSqlEngine engine = null!;
    private RequestsModuleHost module = null!;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        var connectionString = await postgres.CreateDatabaseAsync(Token);
        data = NpgsqlDataSource.Create(connectionString);
        engine = new PostgreSqlEngine(connectionString);
        // A Sinew messaging host registers the accessor; the consumer reads the delivery transaction from it.
        module = await RequestsModuleHost.StartAsync(engine.Configure, Token,
            register: services => services.AddScoped<StoreTransactionAccessor>());
        await module.PendingAsync("R42");
        RequestsModuleHost.Saved(await module.SendAsync(Actors.Priya, new ApproveRequest("R42", 2, null)));
    }

    public async ValueTask DisposeAsync()
    {
        await module.DisposeAsync();
        await engine.DisposeAsync();
        await data.DisposeAsync();
    }

    private static ResourceProvisionedV1 Provisioned(string task, bool attributable = true) =>
        new("R42", 2, "op-" + task, task, task + "-ref", attributable);

    /// <summary>Records the inbox entry, runs the handler in the same transaction, then commits or rolls back.</summary>
    private async Task<InboxOutcome> DeliverAsync(ResourceProvisionedV1 message, bool commit)
    {
        var store = new PostgreSqlMessageStore(data, RequestsModuleHost.Time, new PostgreSqlStoreOptions());
        await using var connection = await data.OpenConnectionAsync(Token);
        await using var transaction = await connection.BeginTransactionAsync(Token);
        var delivery = store.Join(connection, transaction);
        var recorded = await delivery.RecordInboxAsync(
            new InboxEntry("inventory", "requests", "provisioned-" + message.OperationId, new byte[] { 1 }), Token);
        if (recorded == InboxOutcome.Recorded)
        {
            await using var scope = module.Services.CreateAsyncScope();
            scope.ServiceProvider.GetRequiredService<ICallerContextAccessor>().Set(new ConsumerCaller());
            using (scope.ServiceProvider.GetRequiredService<StoreTransactionAccessor>().Use(delivery))
                await scope.ServiceProvider.GetRequiredService<IEventHandler<ResourceProvisionedV1>>()
                    .HandleAsync(message, Token);
        }

        if (commit)
            await transaction.CommitAsync(Token);
        else
            await transaction.RollbackAsync(Token);
        return recorded;
    }

    private Task<long> CountAsync(string sql) => engine.ScalarAsync<long>(sql, Token);

    private Task<long> InboxAsync() =>
        CountAsync("SELECT count(*) FROM sinew.inbox WHERE consumer = 'requests';");

    private Task<long> OutcomesAsync() => CountAsync("SELECT count(*) FROM requests.resource_outcomes;");

    private Task<long> ReleasesAsync() =>
        CountAsync("SELECT count(*) FROM sinew.outbox WHERE message_type = 'requests.release-resource';");

    [Fact]
    public async Task The_inbox_record_and_the_outcome_commit_together()
    {
        RequestsModuleHost.Saved(await module.SendAsync(Actors.Maya, new CancelRequest("R42", 2)));

        Assert.Equal(InboxOutcome.Recorded, await DeliverAsync(Provisioned("database"), commit: true));

        Assert.Equal((1L, 1L, 1L), (await InboxAsync(), await OutcomesAsync(), await ReleasesAsync()));
        Assert.Equal("release-op-database", await engine.ScalarAsync<string>(
            "SELECT message_id FROM sinew.outbox WHERE message_type = 'requests.release-resource';", Token));
        Assert.Equal(InboxOutcome.Duplicate, await DeliverAsync(Provisioned("database"), commit: true));
        Assert.Equal((1L, 1L, 1L), (await InboxAsync(), await OutcomesAsync(), await ReleasesAsync()));
    }

    [Fact]
    public async Task A_rolled_back_delivery_leaves_neither_the_inbox_record_nor_the_effect()
    {
        RequestsModuleHost.Saved(await module.SendAsync(Actors.Maya, new CancelRequest("R42", 2)));

        await DeliverAsync(Provisioned("database"), commit: false);
        Assert.Equal((0L, 0L, 0L), (await InboxAsync(), await OutcomesAsync(), await ReleasesAsync()));

        // The redelivery after the rollback is handled as the first.
        Assert.Equal(InboxOutcome.Recorded, await DeliverAsync(Provisioned("database"), commit: true));
        Assert.Equal((1L, 1L, 1L), (await InboxAsync(), await OutcomesAsync(), await ReleasesAsync()));
    }

    [Fact]
    public async Task Concurrent_outcomes_of_one_case_still_make_it_ready_once_all_are_accepted()
    {
        await engine.ScalarAsync<int>("""
            INSERT INTO requests.evidence_receipts
                (tenant_id, request_id, review_revision, subject_id, source, accepted_at, expires_at)
            VALUES ('inventory', 'R42', 2, 'maya', 'test', '2026-01-01T00:00:00Z', '2100-01-01T00:00:00Z')
            RETURNING 1;
            """, Token);

        await Task.WhenAll(new[] { "repository", "database", "tools", "workspace", "training" }
            .Select(task => DeliverAsync(Provisioned(task), commit: true)));

        Assert.Equal(5L, await CountAsync("SELECT count(*) FROM requests.resource_outcomes WHERE accepted;"));
        Assert.Equal("ready", (await engine.ReadAsync("R42", Token)).State);
        Assert.Equal(0L, await ReleasesAsync());
    }
}
