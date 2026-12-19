namespace ServiceMind.Fulfilment;

/// <summary>The request a task belongs to, as a provider needs it.</summary>
/// <param name="Tenant">The tenant.</param>
/// <param name="Id">The request, for example R42.</param>
/// <param name="Requester">The person the resource is for.</param>
/// <param name="Days">The approved duration in days.</param>
/// <param name="ReuseDatabase">Whether the approved terms reuse an existing development database.</param>
public sealed record ProviderRequest(string Tenant, string Id, string Requester, int Days, bool ReuseDatabase);

/// <summary>The task a provider call is for.</summary>
/// <param name="Kind">The task kind, for example database.</param>
/// <param name="Operation">The task's operation identity, which the provider uses to find an earlier attempt.</param>
/// <param name="Reference">The provider's reference once known, which a release must match exactly.</param>
/// <param name="Attributable">Whether this operation created the resource.</param>
public sealed record ProviderTask(string Kind, string Operation, string? Reference, bool Attributable);

/// <summary>One provider call: the request, the task and whether the task may start new work.</summary>
public sealed record TaskWork(ProviderRequest Request, ProviderTask Task, bool MayStart);

/// <summary>What a provider reports for an operation.</summary>
/// <param name="Operation">The operation the result belongs to; it must match the task's.</param>
/// <param name="Reference">The resource or access the provider holds for the operation.</param>
/// <param name="Attributable">Whether this operation created the resource, so releasing it is Fulfilment's duty.</param>
/// <param name="Released">Whether the provider has released it.</param>
public sealed record ProviderResult(string Operation, string Reference, bool Attributable, bool Released);

/// <summary>
/// A provider of onboarding resources. Every call is keyed by the task's operation identity, so a repeated call after a
/// lost reply finds the first attempt instead of creating a second resource.
/// </summary>
public interface IResourceProvider
{
    /// <summary>The provider's record of the operation, or null when it has none.</summary>
    Task<ProviderResult?> Find(TaskWork work, CancellationToken ct);

    /// <summary>Creates or grants the resource for the operation, or returns what an earlier call created.</summary>
    Task<ProviderResult> Apply(TaskWork work, CancellationToken ct);

    /// <summary>Releases exactly the resource the operation created.</summary>
    Task Release(TaskWork work, CancellationToken ct);
}

/// <summary>
/// The provider may have applied the change, but its reply did not arrive. Fulfilment records the task as uncertain
/// and asks the provider for the operation again before it repeats anything.
/// </summary>
public sealed class ProviderReplyLostException : Exception
{
    public ProviderReplyLostException()
        : base("The provider reply was lost.")
    {
    }

    public ProviderReplyLostException(string message)
        : base(message)
    {
    }

    public ProviderReplyLostException(string message, Exception inner)
        : base(message, inner)
    {
    }
}
