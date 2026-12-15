using System.Text.Json;
using Azure.Identity;
using Npgsql;

namespace ServiceMind.Demo;

internal sealed class WorkflowWorker(DemoStore store, IResourceProvider provider, IServiceProvider services,
    ILogger<WorkflowWorker> log) : BackgroundService
{
    private readonly NpgsqlDataSource? postgres = services.GetService<NpgsqlDataSource>();

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                if (postgres is null)
                {
                    for (var count = 0; count < 12 && store.RelayNext(); count++) { }
                    for (var count = 0; count < 24 && store.DeliverNext(); count++) { }
                    await ProcessOne(stoppingToken);
                }
                else
                {
                    await WithExecutionLease(stoppingToken);
                }
            }
            catch (System.Data.Common.DbException error) when (!stoppingToken.IsCancellationRequested)
            {
                log.LogWarning("Storage unavailable ({Category}). Retained provider work will be checked again.",
                    error.GetType().Name);
            }
            await Task.Delay(TimeSpan.FromMilliseconds(postgres is null ? 120 : 350), stoppingToken);
        }
    }

    private async Task WithExecutionLease(CancellationToken ct)
    {
        // One provider executor per database in this release. The network call runs outside a database transaction.
        await using var connection = await postgres!.OpenConnectionAsync(ct);
        await using var acquire = new NpgsqlCommand("SELECT pg_try_advisory_lock(434582148302)", connection);
        if (await acquire.ExecuteScalarAsync(ct) is not true) return;
        try
        {
            await ProcessOne(ct);
            await CheckTraining(ct);
        }
        finally
        {
            if (connection.State == System.Data.ConnectionState.Open)
            {
                using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(2));
                await using var release = new NpgsqlCommand("SELECT pg_advisory_unlock(434582148302)", connection);
                await release.ExecuteScalarAsync(deadline.Token);
            }
        }
    }

    private async Task CheckTraining(CancellationToken ct)
    {
        if (provider is not ITrainingCompletionSource training ||
            store.NextTrainingCheck(training.PollInterval) is not { } check) return;
        try
        {
            if (await training.IsComplete(check, ct))
                store.RecordCourseCompletion(check);
        }
        catch (Exception error) when (!ct.IsCancellationRequested && error is
            HttpRequestException or TaskCanceledException or JsonException or InvalidDataException or KeyNotFoundException)
        {
            log.LogWarning("Course completion has not been confirmed for an approved plan ({Category}).", error.GetType().Name);
        }
    }

    private async Task ProcessOne(CancellationToken ct)
    {
        store.EnqueueDueRelease();
        if (store.NextProviderWork() is not { } work) return;
        try
        {
            await ExecuteProviderWork(work, ct);
        }
        catch (Exception error) when (!ct.IsCancellationRequested && error is
            HttpRequestException or TaskCanceledException or JsonException or InvalidDataException or AuthenticationFailedException
            or FileNotFoundException or KeyNotFoundException or NpgsqlException)
        {
            store.RecordProviderFailure(work);
            log.LogWarning("Provider operation {Operation} is retained for reconciliation ({Category}).",
                work.Task.Operation, error.GetType().Name);
        }
    }

    private async Task ExecuteProviderWork(TaskWork work, CancellationToken ct)
    {
        if (work.Task.State == "release-pending")
        {
            await provider.Release(work, ct);
            store.RecordRelease(work);
            return;
        }
        var existing = await provider.Find(work, ct);
        if (existing is not null || !work.MayStart)
        {
            store.RecordProviderOutcome(work, existing);
            return;
        }

        var result = await provider.Apply(work, ct);
        if (postgres is null && store.TakeLostReply())
        {
            store.RecordUncertain(work);
            await Task.Delay(TimeSpan.FromMilliseconds(900), ct);
            return;
        }
        store.RecordProviderOutcome(work, result);
    }
}
