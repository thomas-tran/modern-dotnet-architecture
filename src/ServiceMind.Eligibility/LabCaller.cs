using System.Security.Claims;
using Sinew;

namespace ServiceMind.Eligibility;

// Synthetic callers exist only in the stateless lab. Never map an HTTP field to a real identity.
internal sealed record LabCaller(CallerKind Kind, string? UserId, string? ServiceId) : ICallerContext
{
    public string Tenant => "demo";
    public DateTimeOffset? Deadline => null;
    public string? ActingFor => Kind == CallerKind.Agent ? "manager" : null;
    public IReadOnlyList<Claim> Claims => [];

    public static LabCaller? FromScenario(string? actor) => actor switch
    {
        "manager" or "employee" => new(CallerKind.User, actor, null),
        "agent" => new(CallerKind.Agent, null, "assistant"),
        _ => null
    };
}

internal sealed class LabPolicies : IAccessPolicyEvaluator
{
    public ValueTask<AccessDecision> EvaluateAsync(string policy, ICallerContext caller, CancellationToken ct) =>
        new(policy == "Requests.Review" && caller.UserId == "manager"
            ? AccessDecision.Allow
            : AccessDecision.Deny("reviewer-required"));
}
