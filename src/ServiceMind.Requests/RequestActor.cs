using System.Security.Claims;
using Sinew;

namespace ServiceMind.Requests;

internal sealed record RequestActor(CallerKind Kind, string Tenant, string? UserId,
    string? ServiceId = null) : ICallerContext
{
    public DateTimeOffset? Deadline => null;
    public string? ActingFor => Kind == CallerKind.Agent ? "maya" : null;
    public IReadOnlyList<Claim> Claims => [];

    public static RequestActor? Parse(string name) => name switch
    {
        "maya" => new(CallerKind.User, "inventory", "maya"),
        "priya" => new(CallerKind.User, "inventory", "priya"),
        "other-reviewer" => new(CallerKind.User, "other", "priya"),
        "assistant" => new(CallerKind.Agent, "inventory", null, "assistant"),
        _ => null
    };
}

internal sealed class ReviewPolicy : IAccessPolicyEvaluator
{
    public ValueTask<AccessDecision> EvaluateAsync(string policy, ICallerContext caller, CancellationToken ct) =>
        new(policy == "Requests.Review" && caller.UserId == "priya"
            ? AccessDecision.Allow
            : AccessDecision.Deny("reviewer-required"));
}
