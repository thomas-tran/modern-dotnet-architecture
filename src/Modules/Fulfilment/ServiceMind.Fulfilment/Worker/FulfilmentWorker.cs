using System.Data.Common;
using System.Text.Json;
using Azure.Identity;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ServiceMind.Fulfilment.Domain;
using ServiceMind.Fulfilment.Persistence;
using ServiceMind.Requests.Contracts;

namespace ServiceMind.Fulfilment.Worker;

/// <summary>
/// Works through due tasks. Each task is leased; the provider call runs outside any database transaction; the outcome
/// is settled under the same lease. A task waiting for training asks Requests again later, a lost reply makes the task
/// uncertain so the next attempt looks the operation up first, and a task that keeps failing stops and needs attention.
/// </summary>
internal sealed partial class FulfilmentWorker(IFulfilmentStore store, IResourceProvider provider,
    IRequestsReader requests, IProviderWorkGate gate, FulfilmentOptions options, TimeProvider time,
    ILogger<FulfilmentWorker> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            var worked = false;
            try
            {
                worked = await RunOnceAsync(stoppingToken);
            }
            catch (DbException error) when (!stoppingToken.IsCancellationRequested)
            {
                StorageUnavailable(error.GetType().Name);
            }

            if (!worked)
                await Task.Delay(options.IdleDelay, time, stoppingToken);
        }
    }

    /// <summary>Settles one due expiry or works one due task. False when there was nothing to do.</summary>
    internal async Task<bool> RunOnceAsync(CancellationToken ct)
    {
        var now = time.GetUtcNow();
        if (await store.ExpireNextAsync(now, ct))
            return true;
        if (await gate.IsHeldAsync(ct))
            return false;
        var lease = await store.TryLeaseAsync(Guid.NewGuid().ToString("N"), now, now + options.LeaseDuration, ct);
        if (lease is null)
            return false;
        await ProcessAsync(lease, ct);
        return true;
    }

    private async Task ProcessAsync(TaskLease lease, CancellationToken ct)
    {
        var (job, task) = (lease.Job, lease.Task);
        if (task.State is TaskStates.Queued or TaskStates.WaitingTraining && job.CancelledAt is null)
        {
            // The start gate: the approved revision must still be current, and so must training evidence if needed.
            var facts = await requests.CheckStartAsync(job.Tenant, job.RequestId, job.Revision, ct);
            var recheck = time.GetUtcNow() + options.TrainingRecheck;
            if (facts is not { Approved: true })
            {
                await store.CompleteAsync(lease, new TaskOutcome.Deferred(recheck), time.GetUtcNow(), ct);
                return;
            }

            if (task.NeedsTraining && !facts.TrainingCurrent)
            {
                await store.CompleteAsync(lease, new TaskOutcome.AwaitingTraining(recheck), time.GetUtcNow(), ct);
                return;
            }
        }

        if (await store.BeginAttemptAsync(lease, ct) is not { } attempt)
            return;
        TaskOutcome outcome;
        try
        {
            outcome = attempt.Task.State == TaskStates.ReleasePending
                ? await ReleaseAsync(attempt, ct)
                : await AllocateAsync(attempt, ct);
        }
        catch (ProviderReplyLostException)
        {
            ReplyLost(attempt.Task.Operation);
            outcome = new TaskOutcome.Failed(ReplyLost: true);
        }
        catch (Exception error) when (!ct.IsCancellationRequested && IsProviderFailure(error))
        {
            Retained(attempt.Task.Operation, error.GetType().Name);
            outcome = new TaskOutcome.Failed(ReplyLost: false);
        }

        await store.CompleteAsync(attempt, outcome, time.GetUtcNow(), ct);
    }

    private async Task<TaskOutcome> AllocateAsync(TaskLease attempt, CancellationToken ct)
    {
        var cancelled = attempt.Job.CancelledAt is not null;
        var work = Work(attempt, mayStart: !cancelled);
        // Look the operation up first: an earlier attempt may have created the resource before its reply was lost.
        var existing = await provider.Find(work, ct);
        if (existing is not null || cancelled)
            return new TaskOutcome.Provider(Matching(existing, attempt));
        return new TaskOutcome.Provider(Matching(await provider.Apply(work, ct), attempt));
    }

    private async Task<TaskOutcome> ReleaseAsync(TaskLease attempt, CancellationToken ct)
    {
        await provider.Release(Work(attempt, mayStart: false), ct);
        return new TaskOutcome.Released();
    }

    private static ProviderResult? Matching(ProviderResult? result, TaskLease attempt) =>
        result is null || result.Operation == attempt.Task.Operation
            ? result
            : throw new InvalidDataException("The provider answered for another operation.");

    private static TaskWork Work(TaskLease lease, bool mayStart) => new(
        new ProviderRequest(lease.Job.Tenant, lease.Job.RequestId, lease.Job.Requester, lease.Job.Days,
            lease.Job.ReuseDatabase),
        new ProviderTask(lease.Task.Kind, lease.Task.Operation, lease.Task.Reference, lease.Task.Attributable),
        mayStart);

    private static bool IsProviderFailure(Exception error) => error is HttpRequestException or TaskCanceledException
        or TimeoutException or JsonException or InvalidDataException or AuthenticationFailedException
        or FileNotFoundException or KeyNotFoundException or IOException or DbException;

    [LoggerMessage(Level = LogLevel.Warning,
        Message = "Storage unavailable ({Category}). Retained provider work will be checked again.")]
    private partial void StorageUnavailable(string category);

    [LoggerMessage(Level = LogLevel.Warning,
        Message = "The provider reply for operation {Operation} was lost. The next attempt looks it up first.")]
    private partial void ReplyLost(string operation);

    [LoggerMessage(Level = LogLevel.Warning,
        Message = "Provider operation {Operation} is retained for reconciliation ({Category}).")]
    private partial void Retained(string operation, string category);
}
