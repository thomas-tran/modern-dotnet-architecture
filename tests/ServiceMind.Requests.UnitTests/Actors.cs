using System.Security.Claims;
using ServiceMind.Requests;
using Sinew;

namespace ServiceMind.Requests.UnitTests;

/// <summary>A caller for the module tests. Reviewers carry the role claim the review policy admits.</summary>
internal sealed record TestCaller(CallerKind Kind, string? Tenant, string? UserId, string? ServiceId = null,
    bool Reviewer = false) : ICallerContext
{
    public DateTimeOffset? Deadline => null;

    public string? ActingFor => null;

    public IReadOnlyList<Claim> Claims =>
        Reviewer ? [new Claim(ClaimTypes.Role, RequestsAccess.ReviewerRole)] : [];
}

/// <summary>The lab's cast, as module callers. Priya holds the only reviewer grant, for Inventory.</summary>
internal static class Actors
{
    public static TestCaller Maya { get; } = new(CallerKind.User, "inventory", "maya");
    public static TestCaller Priya { get; } = new(CallerKind.User, "inventory", "priya", Reviewer: true);

    /// <summary>Priya's identity in another tenant, where she holds no grant and R42 does not exist.</summary>
    public static TestCaller OtherReviewer { get; } = new(CallerKind.User, "other", "priya", Reviewer: true);

    public static TestCaller Assistant { get; } = new(CallerKind.Agent, "inventory", null, "assistant", Reviewer: true);

    /// <summary>An Inventory colleague who neither submitted the case nor holds a reviewer grant.</summary>
    public static TestCaller Sam { get; } = new(CallerKind.User, "inventory", "sam");

    /// <summary>A reviewer by role whose tenant has no grant for them: the role alone does not reveal cases.</summary>
    public static TestCaller Ravi { get; } = new(CallerKind.User, "inventory", "ravi", Reviewer: true);

    public static RequestsReviewer[] Grants { get; } = [new("inventory", "priya")];
}

/// <summary>
/// The same rule as the lab host: the review policy admits the reviewer role. The training policy admits the trainer
/// role, which only the onboarding tests' callers carry.
/// </summary>
internal sealed class RolePolicy : IAccessPolicyEvaluator
{
    public ValueTask<AccessDecision> EvaluateAsync(string policy, ICallerContext caller, CancellationToken ct) =>
        new(policy switch
        {
            RequestsAccess.ReviewPolicy => Holds(caller, RequestsAccess.ReviewerRole),
            RequestsAccess.TrainingPolicy => Holds(caller, RequestsAccess.TrainerRole),
            _ => false
        }
            ? AccessDecision.Allow
            : AccessDecision.Deny(policy == RequestsAccess.ReviewPolicy ? "reviewer-required" : "trainer-required"));

    private static bool Holds(ICallerContext caller, string role) =>
        caller.Claims.Any(claim => claim.Type == ClaimTypes.Role && claim.Value == role);
}
