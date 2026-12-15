namespace ServiceMind.Demo;

internal sealed class WorkflowWorker(DemoStore store, ProviderSimulator provider, ILogger<WorkflowWorker> log)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                for (var count = 0; count < 12 && store.RelayNext(); count++) { }
                for (var count = 0; count < 24 && store.DeliverNext(); count++) { }
                store.EnqueueDueRelease();
                if (store.NextProviderWork() is { } work)
                    await ExecuteProviderWork(work, stoppingToken);
            }
            catch (Microsoft.Data.Sqlite.SqliteException error)
            {
                log.LogWarning(error, "A local storage operation failed. Retained work will be checked again.");
            }
            await Task.Delay(TimeSpan.FromMilliseconds(120), stoppingToken);
        }
    }

    private async Task ExecuteProviderWork(TaskWork work, CancellationToken ct)
    {
        if (work.Task.State == "release-pending")
        {
            provider.Release(work);
            store.RecordRelease(work);
            return;
        }
        // Look up an existing effect before creating one. This also works after process restart.
        var existing = provider.Find(work.Task.Operation);
        if (existing is not null || !work.MayStart)
        {
            store.RecordProviderOutcome(work, existing);
            return;
        }

        var result = provider.Apply(work);
        if (store.TakeLostReply())
        {
            store.RecordUncertain(work);
            await Task.Delay(TimeSpan.FromMilliseconds(900), ct);
            return;
        }
        store.RecordProviderOutcome(work, result);
    }
}
