using System.Security.Cryptography;
using System.Text;
using ServiceMind.Requests.Contracts;

namespace ServiceMind.Fulfilment.Domain;

/// <summary>The task states. A task moves forward only; release and cancellation are states, not deletions.</summary>
internal static class TaskStates
{
    public const string Queued = "queued";
    public const string WaitingTraining = "waiting-training";
    public const string Running = "running";
    public const string Uncertain = "uncertain";
    public const string Ready = "ready";
    public const string ReleasePending = "release-pending";
    public const string Released = "released";
    public const string Preserved = "preserved";
    public const string Cancelled = "cancelled";
    public const string NeedsAttention = "needs-attention";

    /// <summary>States a worker may lease: work still to do or still to confirm.</summary>
    public static readonly string[] Workable = [Queued, WaitingTraining, Running, Uncertain, ReleasePending];
}

/// <summary>The onboarding catalogue's tasks and the rules that need no I/O.</summary>
internal static class TaskRules
{
    /// <summary>The tasks of one approved request, in catalogue order: the ones Requests requires.</summary>
    public static readonly string[] Kinds = [.. OnboardingTasks.Required];

    /// <summary>Repository and workspace access need current training; a contractor's database does too.</summary>
    public static bool NeedsTraining(string kind, bool contractor) => OnboardingTasks.NeedsTraining(kind, contractor);

    public static int Order(string kind) => Array.IndexOf(Kinds, kind) is var index and >= 0 ? index : Kinds.Length;

    /// <summary>
    /// The task's own operation identity: 32 lowercase hex characters derived from the request's allocation and the
    /// task kind. A redelivered instruction derives the same identities, so a provider sees one operation per task.
    /// </summary>
    public static string OperationFor(string allocation, string kind) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes($"{allocation}/{kind}")))[..32];

    /// <summary>The idempotency key of a release, derived from the operation. Requests derives the same key.</summary>
    public static string ReleaseKey(string operation) => ReleaseKeys.For(operation);

    /// <summary>
    /// The state a cancellation leaves a task in, or null when nothing changes yet. Unstarted work is cancelled; shared
    /// or already held access is preserved. A task still with the provider keeps the job's cancellation intent, so its
    /// outcome decides. A resource this operation created stays until Requests, which has seen or will see its
    /// <c>ResourceProvisionedV1</c>, asks for its release.
    /// </summary>
    public static string? OnCancel(string state, string kind, bool attributable) => state switch
    {
        TaskStates.Queued or TaskStates.WaitingTraining => TaskStates.Cancelled,
        TaskStates.Ready when attributable && kind != "training" => null,
        TaskStates.Ready => TaskStates.Preserved,
        _ => null
    };

    /// <summary>
    /// What a release instruction does to a task. Both the operation and the reference must match, and the key must be
    /// the operation's own, before anything is cleaned up. A created resource that is ready is released; a release
    /// already pending or confirmed is the same release repeated. Anything else is not Fulfilment's to release here.
    /// </summary>
    public static ReleaseVerdict OnRelease(TaskRecord? task, string requestId, string reference, string releaseKey)
    {
        if (task is null || task.RequestId != requestId || task.Reference != reference
            || releaseKey != ReleaseKey(task.Operation))
            return ReleaseVerdict.Mismatch;
        return task.State switch
        {
            TaskStates.ReleasePending or TaskStates.Released => ReleaseVerdict.Repeat,
            TaskStates.Ready when task.Attributable && task.Kind != "training" => ReleaseVerdict.Release,
            _ => ReleaseVerdict.NotReleasable
        };
    }

    /// <summary>The state and detail a provider outcome leads to.</summary>
    public static (string State, string Detail) AfterOutcome(string kind, bool cancelled, ProviderResult? result)
    {
        if (result is null)
            return cancelled
                ? (TaskStates.Cancelled, "The request was cancelled before the provider started this task.")
                : (TaskStates.Queued, "The provider has no record of this operation yet.");
        if (result.Released)
            return (TaskStates.Released, "The provider confirmed that the original resource was released.");
        if (cancelled)
            return result.Attributable
                ? (TaskStates.ReleasePending, "The result was retained for release.")
                : (TaskStates.Preserved, "Shared access or the existing resource remains available.");
        return (TaskStates.Ready, kind == "training" ? "Course assignment recorded. Completion is checked separately."
            : result.Attributable ? "The provider confirmed the original allocation."
            : "Shared access or an existing resource was verified.");
    }
}

/// <summary>What a release instruction does: release, repeat a release already under way, or nothing.</summary>
internal enum ReleaseVerdict { Release, Repeat, Mismatch, NotReleasable }
