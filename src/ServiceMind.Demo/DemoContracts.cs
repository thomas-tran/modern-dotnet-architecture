using System.Security.Claims;
using Sinew;

namespace ServiceMind.Demo;

internal sealed record DemoActor(CallerKind Kind, string Tenant, string? UserId,
    string? ServiceId = null, string? ActingFor = null, string[]? Roles = null,
    string? ReviewerId = null, string? DisplayName = null) : ICallerContext
{
    public IReadOnlyList<Claim> Claims => [];
    public DateTimeOffset? Deadline => null;
    public bool IsReviewer => Kind == CallerKind.User && (Roles?.Contains("ServiceMind.Reviewer") ?? UserId == "priya");
    public bool IsOperator => Kind == CallerKind.User && (Roles?.Contains("ServiceMind.Operator") ?? UserId == "oliver");
    public bool IsKnowledgePublisher => Kind == CallerKind.User &&
        (Roles?.Contains("ServiceMind.KnowledgePublisher") ?? UserId == "oliver");
    public bool IsChangeReviewer => Kind == CallerKind.User && Roles?.Contains("ServiceMind.ChangeReviewer") == true;
    public bool IsMajorCommander => Kind == CallerKind.User && Roles?.Contains("ServiceMind.MajorCommander") == true;
    public bool IsRecoveryReviewer => Kind == CallerKind.User && Roles?.Contains("ServiceMind.RecoveryReviewer") == true;
    public bool IsAnalyticsViewer => Kind == CallerKind.User && Roles?.Contains("ServiceMind.AnalyticsViewer") == true;
    public bool IsSlaManager => Kind == CallerKind.User && Roles?.Contains("ServiceMind.SlaManager") == true;
    public bool IsRemediationOperator => Kind == CallerKind.User && Roles?.Contains("ServiceMind.RemediationOperator") == true;
    public bool IsRemediationReviewer => Kind == CallerKind.User && Roles?.Contains("ServiceMind.RemediationReviewer") == true;
    public bool IsInventoryManager => Kind == CallerKind.User && Roles?.Contains("ServiceMind.InventoryManager") == true;
    public bool IsAutomationManager => Kind == CallerKind.User && Roles?.Contains("ServiceMind.AutomationManager") == true;
    public bool IsAutomationReviewer => Kind == CallerKind.User && Roles?.Contains("ServiceMind.AutomationReviewer") == true;
    public bool IsEmployee => Kind == CallerKind.User &&
        (Roles?.Any(role => role is "ServiceMind.Employee" or "ServiceMind.Contractor") ?? UserId is "maya" or "daniel");
    public bool IsContractor => Roles?.Contains("ServiceMind.Contractor") ?? UserId == "daniel";
    public bool IsTrainer => Roles?.Contains("ServiceMind.TrainingVerifier") ?? IsOperator;
    public bool IsFixture => Roles is null;

    public static DemoActor? Parse(string actor) => actor switch
    {
        "maya" or "daniel" or "priya" or "oliver" => new(CallerKind.User, "inventory", actor),
        "other-reviewer" => new(CallerKind.User, "other-team", "priya"),
        "desk-analyst" => new(CallerKind.User, "inventory", actor, Roles: ["ServiceMind.Queue.ServiceDesk"]),
        "network-analyst" => new(CallerKind.User, "inventory", actor, Roles: ["ServiceMind.Queue.NetworkSupport"]),
        "network-change-reviewer" => new(CallerKind.User, "inventory", actor, Roles: ["ServiceMind.Queue.NetworkSupport", "ServiceMind.ChangeReviewer"]),
        "payroll-analyst" => new(CallerKind.User, "inventory", actor, Roles: ["ServiceMind.Queue.PayrollSupport"]),
        "payroll-change-reviewer" => new(CallerKind.User, "inventory", actor, Roles: ["ServiceMind.Queue.PayrollSupport", "ServiceMind.ChangeReviewer"]),
        "network-commander" => new(CallerKind.User,"inventory",actor,Roles:["ServiceMind.Queue.NetworkSupport","ServiceMind.MajorCommander"]),
        "payroll-commander" => new(CallerKind.User,"inventory",actor,Roles:["ServiceMind.Queue.PayrollSupport","ServiceMind.MajorCommander"]),
        "network-recovery-reviewer" => new(CallerKind.User,"inventory",actor,Roles:["ServiceMind.Queue.NetworkSupport","ServiceMind.RecoveryReviewer"]),
        "payroll-recovery-reviewer" => new(CallerKind.User,"inventory",actor,Roles:["ServiceMind.Queue.PayrollSupport","ServiceMind.RecoveryReviewer"]),
        "executive-analytics" => new(CallerKind.User,"inventory",actor,Roles:["ServiceMind.AnalyticsViewer"]),
        "other-analytics" => new(CallerKind.User,"other-team",actor,Roles:["ServiceMind.AnalyticsViewer"]),
        "network-sla-manager" => new(CallerKind.User,"inventory",actor,Roles:["ServiceMind.Queue.NetworkSupport","ServiceMind.SlaManager"]),
        "payroll-sla-manager" => new(CallerKind.User,"inventory",actor,Roles:["ServiceMind.Queue.PayrollSupport","ServiceMind.SlaManager"]),
        "other-network-analyst" => new(CallerKind.User, "other-team", actor, Roles: ["ServiceMind.Queue.NetworkSupport"]),
        "network-on-call" => new(CallerKind.User, "inventory", actor, Roles: ["ServiceMind.Queue.NetworkOnCall"]),
        "payroll-on-call" => new(CallerKind.User,"inventory",actor,Roles:["ServiceMind.Queue.PayrollOnCall"]),
        "network-remediation-operator" => new(CallerKind.User,"inventory",actor,Roles:["ServiceMind.Queue.NetworkSupport","ServiceMind.RemediationOperator"]),
        "payroll-remediation-operator" => new(CallerKind.User,"inventory",actor,Roles:["ServiceMind.Queue.PayrollSupport","ServiceMind.RemediationOperator"]),
        "network-remediation-reviewer" => new(CallerKind.User,"inventory",actor,Roles:["ServiceMind.Queue.NetworkSupport","ServiceMind.RemediationReviewer"]),
        "payroll-remediation-reviewer" => new(CallerKind.User,"inventory",actor,Roles:["ServiceMind.Queue.PayrollSupport","ServiceMind.RemediationReviewer"]),
        "network-inventory-manager" => new(CallerKind.User,"inventory",actor,Roles:["ServiceMind.Queue.NetworkSupport","ServiceMind.InventoryManager"]),
        "payroll-inventory-manager" => new(CallerKind.User,"inventory",actor,Roles:["ServiceMind.Queue.PayrollSupport","ServiceMind.InventoryManager"]),
        "enterprise-inventory-manager" => new(CallerKind.User,"inventory",actor,Roles:["ServiceMind.Queue.NetworkSupport","ServiceMind.Queue.PayrollSupport","ServiceMind.InventoryManager","ServiceMind.RemediationOperator"]),
        "enterprise-inventory-reviewer" => new(CallerKind.User,"inventory",actor,Roles:["ServiceMind.Queue.NetworkSupport","ServiceMind.Queue.PayrollSupport","ServiceMind.InventoryManager","ServiceMind.ChangeReviewer","ServiceMind.RemediationReviewer"]),
        "network-automation-manager" => new(CallerKind.User,"inventory",actor,Roles:["ServiceMind.Queue.NetworkSupport","ServiceMind.AutomationManager"]),
        "payroll-automation-manager" => new(CallerKind.User,"inventory",actor,Roles:["ServiceMind.Queue.PayrollSupport","ServiceMind.AutomationManager"]),
        "network-automation-reviewer" => new(CallerKind.User,"inventory",actor,Roles:["ServiceMind.Queue.NetworkSupport","ServiceMind.AutomationReviewer"]),
        "payroll-automation-reviewer" => new(CallerKind.User,"inventory",actor,Roles:["ServiceMind.Queue.PayrollSupport","ServiceMind.AutomationReviewer"]),
        "enterprise-automation-manager" => new(CallerKind.User,"inventory",actor,Roles:["ServiceMind.Queue.NetworkSupport","ServiceMind.Queue.PayrollSupport","ServiceMind.AutomationManager"]),
        "enterprise-automation-reviewer" => new(CallerKind.User,"inventory",actor,Roles:["ServiceMind.Queue.NetworkSupport","ServiceMind.Queue.PayrollSupport","ServiceMind.AutomationReviewer"]),
        "vpn-discovery" => new(CallerKind.Workload,"inventory",actor,"discovery",Roles:["ServiceMind.Discovery.Vpn"]),
        "payroll-discovery" => new(CallerKind.Workload,"inventory",actor,"discovery",Roles:["ServiceMind.Discovery.Payroll"]),
        "vpn-monitor" => new(CallerKind.Workload,"inventory",actor,"monitoring",Roles:["ServiceMind.Monitoring.Vpn"]),
        "payroll-monitor" => new(CallerKind.Workload,"inventory",actor,"monitoring",Roles:["ServiceMind.Monitoring.Payroll"]),
        "assistant" => new(CallerKind.Agent, "inventory", null, "assistant", "maya"),
        _ => null
    };
}

public sealed record DemoReply(int Code, object Body)
{
    internal static DemoReply Ok(object data) => new(200, data);
    internal static DemoReply Created(object data) => new(201, data);
    internal static DemoReply Reject(int code, string reason) => new(code, new { reason });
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
internal sealed record PlanRow(string Tenant, string Id, string Owner, string Ticket, string State,
    int Revision, int? Days, bool ReuseDatabase, string? Decision, string Candidate, string Reviewer, bool Contractor);
internal sealed record TaskRow(string Kind, string Operation, string State,
    string? Reference, bool Attributable, string? ReleaseKey, string? Detail);
internal sealed record EvidenceChallenge(string Nonce, int Revision, long ExpiresAt);
internal sealed record TaskWork(PlanRow Plan, TaskRow Task, bool MayStart);
internal sealed record ProviderResult(string Operation, string Reference, bool Attributable, bool Released);
