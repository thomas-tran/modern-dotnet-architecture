using System.Security.Claims;
using ServiceMind.Requests;
using Sinew;

namespace ServiceMind.Requests.Api;

/// <summary>
/// A synthetic caller named by the X-Lab-Actor header. The reader labs have no sign-in, so these four fixtures stand in
/// for authenticated identities: Maya and Priya in Inventory, Priya's identity in another tenant, and an assistant.
/// </summary>
internal sealed record LabActor(CallerKind Kind, string Tenant, string? UserId, string? ServiceId = null)
    : ICallerContext
{
    public DateTimeOffset? Deadline => null;

    public string? ActingFor => Kind == CallerKind.Agent ? "maya" : null;

    /// <summary>Priya's identity carries the reviewer role. Her grant for each tenant is data in the module.</summary>
    public IReadOnlyList<Claim> Claims => UserId == "priya" ? [new Claim(ClaimTypes.Role, RequestsAccess.ReviewerRole)] : [];

    /// <summary>The four fixture names, matched exactly. Anything else is no actor.</summary>
    public static LabActor? Parse(string name) => name switch
    {
        "maya" => new(CallerKind.User, "inventory", "maya"),
        "priya" => new(CallerKind.User, "inventory", "priya"),
        "other-reviewer" => new(CallerKind.User, "other", "priya"),
        "assistant" => new(CallerKind.Agent, "inventory", null, "assistant"),
        _ => null
    };

    /// <summary>The fixture's reviewer grant: Priya reviews Inventory. Her identity in the other tenant has no grant.</summary>
    public static RequestsReviewer[] Reviewers { get; } = [new("inventory", "priya")];
}

/// <summary>Admits <see cref="RequestsAccess.ReviewPolicy"/> for a caller with the reviewer role claim.</summary>
internal sealed class LabAccessPolicy : IAccessPolicyEvaluator
{
    public ValueTask<AccessDecision> EvaluateAsync(string policy, ICallerContext caller, CancellationToken ct) =>
        new(policy == RequestsAccess.ReviewPolicy
            && caller.Claims.Any(claim => claim.Type == ClaimTypes.Role && claim.Value == RequestsAccess.ReviewerRole)
                ? AccessDecision.Allow
                : AccessDecision.Deny("reviewer-required"));
}
