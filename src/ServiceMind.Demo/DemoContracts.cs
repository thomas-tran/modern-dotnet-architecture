using System.Security.Claims;
using ServiceMind.Requests;
using Sinew;

namespace ServiceMind.Demo;

/// <summary>
/// The caller the onboarding host sets for every API call: a fixture persona in the demo profile, or the verified
/// identity in the integration and production profiles. Its roles become the claims the modules' policies read.
/// </summary>
internal sealed record DemoActor(CallerKind Kind, string Tenant, string? UserId,
    string? ServiceId = null, string? ActingFor = null, string[]? Roles = null,
    string? ReviewerId = null, string? DisplayName = null) : ICallerContext
{
    public IReadOnlyList<Claim> Claims => [.. RoleClaims()];
    public DateTimeOffset? Deadline => null;
    public bool IsReviewer => Kind == CallerKind.User && (Roles?.Contains("ServiceMind.Reviewer") ?? UserId == "priya");
    public bool IsOperator => Kind == CallerKind.User && (Roles?.Contains("ServiceMind.Operator") ?? UserId == "oliver");
    public bool IsEmployee => Kind == CallerKind.User &&
        (Roles?.Any(role => role is "ServiceMind.Employee" or "ServiceMind.Contractor") ?? UserId is "maya" or "daniel");
    public bool IsContractor => Roles?.Contains("ServiceMind.Contractor") ?? UserId == "daniel";
    public bool IsTrainer => Roles?.Contains("ServiceMind.TrainingVerifier") ?? IsOperator;

    public static DemoActor? Parse(string actor) => actor switch
    {
        "maya" or "daniel" or "priya" or "oliver" => new(CallerKind.User, "inventory", actor),
        "other-reviewer" => new(CallerKind.User, "other-team", "priya"),
        "assistant" => new(CallerKind.Agent, "inventory", null, "assistant", "maya"),
        _ => null
    };

    /// <summary>The caller a local delivery runs as: the named consumer, as Sinew's consumer host would set it.</summary>
    public static DemoActor Consumer(string tenant, string consumer) =>
        new(CallerKind.Workload, tenant, null, "consumer:" + consumer, Roles: []);

    private IEnumerable<Claim> RoleClaims()
    {
        if (IsReviewer) yield return new Claim(ClaimTypes.Role, RequestsAccess.ReviewerRole);
        if (IsOperator) yield return new Claim(ClaimTypes.Role, RequestsAccess.OperatorRole);
        if (IsTrainer) yield return new Claim(ClaimTypes.Role, RequestsAccess.TrainerRole);
    }
}

public sealed record DemoReply(int Code, object Body)
{
    internal static DemoReply Ok(object data) => new(200, data);
    internal static DemoReply Created(object data) => new(201, data);
    /// <summary>A refusal: <c>reason</c> is the sentence the workspace shows, <c>code</c> the module's stable code.</summary>
    internal static DemoReply Reject(int status, string reason, string? code = null) =>
        new(status, code is null ? new { reason } : new { reason, code });
    internal IResult ToHttp() => Results.Json(Body, statusCode: Code);
}

public sealed record IntakeInput(string Id, string Ticket);
public sealed record TermsInput(int ExpectedRevision, int Days, bool ReuseDatabase);
public sealed record RevisionInput(int ExpectedRevision);
public sealed record GrantInput(bool Enabled);
public sealed record ToolInput(string PlanId);
public sealed record ChallengeInput(string Nonce);
public sealed record EvidenceInput(string Nonce, string Presentation);
public sealed record ControlInput(bool PauseRelay, bool PauseTimeline, bool PauseProvider, bool LoseNextReply, bool PauseAfterLostReply = false);
public sealed record Candidate(int? Days, string Source, string Explanation);
