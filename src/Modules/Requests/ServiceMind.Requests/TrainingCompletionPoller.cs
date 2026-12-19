using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ServiceMind.Requests.Contracts;
using ServiceMind.Requests.Domain;
using ServiceMind.Requests.Persistence;

namespace ServiceMind.Requests;

/// <summary>
/// Polls the learning system for staff cases whose course is assigned but not yet evidenced, and records a receipt
/// when the course is complete. It runs in the worker, which holds the learning system's credentials.
/// </summary>
internal sealed partial class TrainingCompletionPoller(
    IRequestsStore store,
    ITrainingCompletionSource source,
    ITrainingAssignments assignments,
    RequestsOptions options,
    TimeProvider time,
    ILogger<TrainingCompletionPoller> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await PollOnceAsync(stoppingToken);
            }
            catch (Exception error) when (error is not OperationCanceledException)
            {
                PollFailed(logger, error);
            }

            await Task.Delay(source.PollInterval, time, stoppingToken);
        }
    }

    internal async Task PollOnceAsync(CancellationToken ct)
    {
        foreach (var waiting in await store.ListAwaitingTrainingAsync(time.GetUtcNow(), ct))
        {
            if (!await assignments.IsAssignedAsync(waiting.Tenant, waiting.Id, ct)
                || !await source.IsCompleteAsync(
                    new TrainingCheck(waiting.Tenant, waiting.Id, waiting.Requester, waiting.Revision), ct))
                continue;

            var now = time.GetUtcNow();
            await using var uow = await store.BeginAsync(ct);
            var current = await uow.FindAsync(waiting.Tenant, waiting.Id, ct);
            if (EvidenceRules.InternalTraining(current) != EvidenceVerdict.Allowed || current!.Revision != waiting.Revision)
                continue;
            await uow.RecordEvidenceAsync(new EvidenceReceipt(current.Tenant, current.Id, current.Revision,
                current.Requester, "learning system completion", now, now + options.InternalTrainingValidity), ct);
            await uow.CommitAsync(ct);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Training completion poll failed; it runs again at the next interval.")]
    private static partial void PollFailed(ILogger logger, Exception error);
}
