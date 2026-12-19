using System.Security.Claims;
using ServiceMind.Fulfilment;
using ServiceMind.Fulfilment.Contracts;
using ServiceMind.Requests;
using Sinew;

namespace ServiceMind.Demo;

/// <summary>
/// Admits the two Requests policies for callers holding the matching role claim. <see cref="DemoActor"/> turns the
/// fixture personas and the verified directory roles into those claims.
/// </summary>
internal sealed class DemoAccessPolicy : IAccessPolicyEvaluator
{
    public ValueTask<AccessDecision> EvaluateAsync(string policy, ICallerContext caller, CancellationToken ct) =>
        new(policy switch
        {
            RequestsAccess.ReviewPolicy when Holds(caller, RequestsAccess.ReviewerRole) => AccessDecision.Allow,
            RequestsAccess.TrainingPolicy when Holds(caller, RequestsAccess.TrainerRole) => AccessDecision.Allow,
            _ => AccessDecision.Deny("role-required")
        });

    private static bool Holds(ICallerContext caller, string role) =>
        caller.Claims.Any(claim => claim.Type == ClaimTypes.Role && claim.Value == role);
}

/// <summary>
/// What intake records about the requester: the reviewer the identity names (Priya for the fixtures, the configured
/// reviewer in production) and whether the requester is a contractor.
/// </summary>
internal sealed class DemoRequesterProfiles : IRequesterProfiles
{
    public ValueTask<RequesterProfile> DescribeAsync(ICallerContext requester, CancellationToken ct) =>
        ValueTask.FromResult(requester is DemoActor actor
            ? new RequesterProfile(actor.ReviewerId ?? "priya", actor.IsContractor)
            : new RequesterProfile(null, false));
}

/// <summary>Answers Requests from Fulfilment's reader: the course counts as assigned once the training task is ready.</summary>
internal sealed class FulfilmentTrainingAssignments(IFulfilmentReader fulfilment) : ITrainingAssignments
{
    public async ValueTask<bool> IsAssignedAsync(string tenant, string requestId, CancellationToken ct) =>
        await fulfilment.ReadJobAsync(tenant, requestId, ct) is { } job
        && job.Tasks.Any(task => task is { Kind: "training", State: "ready" });
}

/// <summary>The demo profile's pause-provider control, as Fulfilment's work gate.</summary>
internal sealed class DemoProviderGate(DemoStore store) : IProviderWorkGate
{
    public ValueTask<bool> IsHeldAsync(CancellationToken ct) => ValueTask.FromResult(store.Controls().PauseProvider);
}

/// <summary>
/// The provider simulator behind the demo profile's lose-next-reply control: the simulator applies the change, then the
/// reply is dropped, so Fulfilment must reconcile by looking the operation up.
/// </summary>
internal sealed class DemoProvider(IResourceProvider simulator, DemoStore store) : IResourceProvider
{
    public Task<ProviderResult?> Find(TaskWork work, CancellationToken ct) => simulator.Find(work, ct);

    public async Task<ProviderResult> Apply(TaskWork work, CancellationToken ct)
    {
        var result = await simulator.Apply(work, ct);
        return store.TakeLostReply() ? throw new ProviderReplyLostException() : result;
    }

    public Task Release(TaskWork work, CancellationToken ct) => simulator.Release(work, ct);
}
