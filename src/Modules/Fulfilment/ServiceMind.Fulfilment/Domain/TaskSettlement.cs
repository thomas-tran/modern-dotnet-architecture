using ServiceMind.Fulfilment.Contracts;

namespace ServiceMind.Fulfilment.Domain;

/// <summary>
/// Decides what an outcome does to a task, from the task and job as they are inside the transaction that records it.
/// A cancellation that arrived while the provider call ran is therefore seen, and a settled task is never reopened. The
/// transition names the resource outcome the same transaction stages for Requests.
/// </summary>
internal static class TaskSettlement
{
    public static TaskTransition? Settle(JobRecord job, TaskRecord task, TaskOutcome outcome, DateTimeOffset now,
        FulfilmentOptions options)
    {
        if (!TaskStates.Workable.Contains(task.State))
            return null;
        var cancelled = job.CancelledAt is not null;
        return outcome switch
        {
            TaskOutcome.Provider provider => AfterProvider(job, task, provider.Result, cancelled, now),
            TaskOutcome.Released => Keep(task, now) with
            {
                State = TaskStates.Released,
                Detail = "The exact provider resource was released.",
                Activity = FulfilmentActivities.ResourceReleased,
                ActivityDetail = $"Released the request's {task.Kind} resource.",
                Outcome = ResourceOutcome.Released
            },
            TaskOutcome.Failed failed => AfterFailure(task, failed.ReplyLost, now, options),
            TaskOutcome.AwaitingTraining waiting => task.State is TaskStates.Queued or TaskStates.WaitingTraining
                ? Keep(task, waiting.RecheckAt) with
                {
                    State = TaskStates.WaitingTraining,
                    Detail = "Waiting for current training evidence for the approved revision."
                }
                : null,
            TaskOutcome.Deferred deferred => Keep(task, deferred.RecheckAt),
            _ => throw new ArgumentOutOfRangeException(nameof(outcome))
        };
    }

    private static TaskTransition AfterProvider(JobRecord job, TaskRecord task, ProviderResult? result,
        bool cancelled, DateTimeOffset now)
    {
        var (state, detail) = TaskRules.AfterOutcome(task.Kind, cancelled, result);
        var expires = state == TaskStates.Ready && result!.Attributable && task.Kind == "database"
            ? now.AddDays(job.Days)
            : (DateTimeOffset?)null;
        // Every confirmed resource is reported to Requests, a late success after cancellation included: Requests decides
        // whether to accept it, and the retained reference is what any release must name.
        var outcome = result switch
        {
            null => ResourceOutcome.None,
            { Released: true } => ResourceOutcome.Released,
            _ => ResourceOutcome.Provisioned
        };
        return new TaskTransition(state, detail, result?.Reference ?? task.Reference,
            result?.Attributable ?? task.Attributable, now, expires,
            state == TaskStates.Queued ? null : FulfilmentActivities.TaskOutcome, $"{task.Kind}: {detail}", outcome);
    }

    private static TaskTransition AfterFailure(TaskRecord task, bool replyLost, DateTimeOffset now,
        FulfilmentOptions options)
    {
        if (task.Attempts >= options.MaxAttempts)
            return Keep(task, now) with
            {
                State = TaskStates.NeedsAttention,
                Detail = $"The provider did not confirm this task after {task.Attempts} attempts. An operator must check it.",
                Activity = FulfilmentActivities.NeedsAttention,
                ActivityDetail = $"The {task.Kind} task needs attention after {task.Attempts} attempts."
            };

        var retry = now + options.RetryDelay(task.Attempts);
        if (replyLost)
            return Keep(task, retry) with
            {
                State = task.State == TaskStates.ReleasePending ? task.State : TaskStates.Uncertain,
                Detail = "The provider reply was lost. Recovery will look up the original operation.",
                Activity = FulfilmentActivities.ProviderReplyLost,
                ActivityDetail = $"Reply lost for {task.Kind}. The original operation remains open."
            };
        // Only the first failure of a running call is news; later retries of an uncertain task stay quiet.
        return task.State == TaskStates.Running
            ? Keep(task, retry) with
            {
                State = TaskStates.Uncertain,
                Detail = "Awaiting provider reconciliation.",
                Activity = FulfilmentActivities.ProviderUncertain,
                ActivityDetail = $"The {task.Kind} result is awaiting reconciliation."
            }
            : Keep(task, retry);
    }

    private static TaskTransition Keep(TaskRecord task, DateTimeOffset next) =>
        new(task.State, task.Detail, task.Reference, task.Attributable, next, task.ExpiresAt, null, null);
}
