namespace ServiceMind.Fulfilment.Domain;

/// <summary>
/// One approved request's fulfilment job. A cancel instruction that arrives first leaves a job with no acceptance yet,
/// so the later instruction creates its tasks already cancelled.
/// </summary>
internal sealed record JobRecord(
    string Tenant,
    string RequestId,
    string Allocation,
    int Revision,
    string Requester,
    bool Contractor,
    bool ReuseDatabase,
    int Days,
    DateTimeOffset? AcceptedAt,
    DateTimeOffset? CancelledAt);

/// <summary>One task as Fulfilment stores it.</summary>
internal sealed record TaskRecord(
    string Tenant,
    string RequestId,
    string Kind,
    string Operation,
    string State,
    string? Reference,
    bool Attributable,
    string? Detail,
    bool NeedsTraining,
    int Attempts,
    DateTimeOffset NextAttemptAt,
    DateTimeOffset? ExpiresAt);

/// <summary>A task a worker holds until <see cref="Until"/>. Every write it makes is guarded by <see cref="Owner"/>.</summary>
internal sealed record TaskLease(JobRecord Job, TaskRecord Task, string Owner, DateTimeOffset Until);

/// <summary>What a worker learned about a leased task.</summary>
internal abstract record TaskOutcome
{
    /// <summary>The provider's answer: the result of a lookup or an allocation, or null when it has no record.</summary>
    public sealed record Provider(ProviderResult? Result) : TaskOutcome;

    /// <summary>The provider confirmed the release of the exact resource.</summary>
    public sealed record Released : TaskOutcome;

    /// <summary>The call failed, or its reply was lost after the provider may have acted.</summary>
    public sealed record Failed(bool ReplyLost) : TaskOutcome;

    /// <summary>Requests has no current training evidence for the revision yet.</summary>
    public sealed record AwaitingTraining(DateTimeOffset RecheckAt) : TaskOutcome;

    /// <summary>Requests does not show the revision as approved; the instruction may be ahead of a cancellation.</summary>
    public sealed record Deferred(DateTimeOffset RecheckAt) : TaskOutcome;
}

/// <summary>
/// The change a settled outcome makes. <see cref="Activity"/> is recorded and <see cref="Outcome"/> is staged in the
/// same transaction as the change.
/// </summary>
internal sealed record TaskTransition(
    string State,
    string? Detail,
    string? Reference,
    bool Attributable,
    DateTimeOffset NextAttemptAt,
    DateTimeOffset? ExpiresAt,
    string? Activity,
    string? ActivityDetail,
    ResourceOutcome Outcome = ResourceOutcome.None);

/// <summary>The resource outcome a transition owes Requests, staged with it.</summary>
internal enum ResourceOutcome
{
    None,

    /// <summary>The provider confirmed a resource for the operation: stage <c>ResourceProvisionedV1</c>.</summary>
    Provisioned,

    /// <summary>The provider confirmed the release of the resource: stage <c>ResourceReleasedV1</c>.</summary>
    Released
}
