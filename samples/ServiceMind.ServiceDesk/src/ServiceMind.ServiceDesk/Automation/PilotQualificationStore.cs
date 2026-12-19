using System.Data.Common;
using static ServiceMind.ServiceDesk.Operations.OperationsData;

namespace ServiceMind.ServiceDesk.Automation;

internal sealed record PilotGate(string Id,string Name,string Requirement);
internal sealed record PilotEvidence(string Gate,int Version,string Reference,string Digest,string Outcome,long ObservedAt,string Summary,
    string Recorder,long RecordedAt,string? ReviewDecision,string? Reviewer,string? ReviewNote,long? ReviewedAt);

public sealed class PilotQualificationStore
{
    private static readonly PilotGate[] Gates=[
        new("azure-deployment","Azure deployment","Check the immutable image, private database, separate identities, Key Vault references and healthy replicas."),
        new("entra-sign-in","Entra sign-in","Use assigned live users to sign in and out; confirm tenant binding, HTTPS, session continuity and denied unassigned access."),
        new("authorization","Authorization and security","Exercise signed workload and user role boundaries, queue isolation, independent approvals, anti-forgery checks and least-privilege database access."),
        new("paging-vpn","VPN paging","Verify the approved test recipient received the trigger and record acknowledged and resolved PagerDuty correlation evidence."),
        new("paging-payroll","Payroll paging","Verify the approved test recipient received the trigger and record acknowledged and resolved PagerDuty correlation evidence."),
        new("remediation-vpn","VPN remediation","Verify the exact allowed disposable target, fixed recipe, independent approval, one provider effect and independent health evidence."),
        new("remediation-payroll","Payroll remediation","Verify the exact allowed disposable target, fixed recipe, independent approval, one provider effect and independent health evidence."),
        new("scalability","Scalability","Record defined workload, data volume, throughput, errors, p95 and resource observations against the pilot target."),
        new("replica-recovery","Application recovery","Observe session and committed-record continuity while restarting an isolated application replica."),
        new("postgres-failover","Managed database failover","Measure recovery after a managed standby transition and verify committed records under traffic."),
        new("point-in-time-restore","Point-in-time restore","Restore to an isolated server, check pre- and post-point markers, permissions, approvals and disabled outbound effects. Record RPO and RTO.")
    ];

    private readonly Sql sql;
    private readonly TimeProvider clock;
    private readonly string profile;
    private readonly string deployment;
    private readonly string release;
    private readonly bool configured;

    internal PilotQualificationStore(Sql sql,TimeProvider clock,string profile,IConfiguration config)
    {
        this.sql=sql;
        this.clock=clock;
        this.profile=profile;
        deployment=config["Pilot:DeploymentId"]??(profile=="production"?"":"local-"+profile);
        release=config["Pilot:ReleaseDigest"]??(profile=="production"?"":"working-copy");
        configured=Text(deployment,128)&&(profile!="production"||RequestId.IsValid(deployment)&&ImageDigest(release));
    }

    internal static void Initialise(Sql sql)=>sql.Write(db=>
    {
        if(sql.IsPostgres)db.Scalar("SELECT pg_advisory_xact_lock(434582148316)");
        return db.Execute("""
            CREATE TABLE IF NOT EXISTS pilot_qualification_evidence (
                tenant TEXT NOT NULL,profile TEXT NOT NULL,deployment TEXT NOT NULL,release TEXT NOT NULL,
                gate TEXT NOT NULL,version INTEGER NOT NULL,reference TEXT NOT NULL,digest TEXT NOT NULL,
                outcome TEXT NOT NULL,observed_at BIGINT NOT NULL,summary TEXT NOT NULL,
                recorder TEXT NOT NULL,recorded_at BIGINT NOT NULL,review_decision TEXT,reviewer TEXT,review_note TEXT,reviewed_at BIGINT,
                PRIMARY KEY(tenant,profile,deployment,release,gate,version));
            """);
    });

    private const string Columns="gate,version,reference,digest,outcome,observed_at,summary,recorder,recorded_at,review_decision,reviewer,review_note,reviewed_at";
    private static string? Optional(DbDataReader r,int i)=>r.IsDBNull(i)?null:r.GetString(i);
    private static PilotEvidence Row(DbDataReader r)=>new(r.GetString(0),r.GetInt32(1),r.GetString(2),r.GetString(3),r.GetString(4),r.GetInt64(5),
        r.GetString(6),r.GetString(7),r.GetInt64(8),Optional(r,9),Optional(r,10),Optional(r,11),r.IsDBNull(12)?null:r.GetInt64(12));
    private static bool HexDigest(string? digest)=>digest is {Length:64}&&digest.All(char.IsAsciiHexDigit);
    private static bool ImageDigest(string digest)=>digest.StartsWith("sha256:",StringComparison.Ordinal)&&HexDigest(digest[7..]);
    private static bool HasScope(DemoActor actor)=>CanAccess(actor,"vpn")&&CanAccess(actor,"payroll")&&(actor.IsAutomationManager||actor.IsAutomationReviewer);
    private static string State(PilotEvidence? item)=>item switch
    {
        null=>"awaiting-evidence",
        {ReviewDecision:null}=>"pending-review",
        {ReviewDecision:"reject"}=>"rejected",
        _=>item.Outcome
    };
    private List<PilotEvidence> History(Sql.Session db,string tenant,string gate)=>db.Query("SELECT "+Columns+" "+"""
         FROM pilot_qualification_evidence WHERE tenant=$p0 AND profile=$p1 AND deployment=$p2 AND release=$p3 AND gate=$p4
         ORDER BY version DESC LIMIT 20
         """,Row,tenant,profile,deployment,release,gate);

    internal DemoReply Read(DemoActor actor)
    {
        if(!HasScope(actor))return Denied();
        return sql.Read(db=>
        {
            var gates=Gates.Select(gate=>
            {
                var history=configured?History(db,actor.Tenant,gate.Id):[];
                var current=history.FirstOrDefault();
                return new {gate,current,state=State(current),history};
            }).ToArray();
            var passed=gates.Count(g=>g.state=="passed");
            return DemoReply.Ok(new {profile,deployment,release,configured,passed,total=Gates.Length,
                status=!configured?"unconfigured":profile!="production"?"rehearsal":passed==Gates.Length?"reviewed":"pending",
                gates});
        });
    }

    internal DemoReply Record(DemoActor actor,RecordPilotEvidence command)
    {
        if(!HasScope(actor)||!actor.IsAutomationManager)return Denied();
        if(!configured)return DemoReply.Reject(409,"Configure the pilot deployment and immutable image digest before recording evidence.");
        var now=clock.GetUtcNow().ToUnixTimeSeconds();
        if(!Gates.Any(g=>g.Id==command.Gate)||command.ExpectedVersion<0||!RequestId.IsValid(command.Reference)||
            !HexDigest(command.Digest)||command.Outcome is not ("passed" or "failed" or "blocked")||
            command.ObservedAt<=0||command.ObservedAt>now+60||!Text(command.Summary))
            return Invalid("Supply the gate, observation time, outcome, opaque evidence reference, SHA-256 digest and summary.");
        return sql.Write(db=>
        {
            var prior=History(db,actor.Tenant,command.Gate).FirstOrDefault();
            if((prior?.Version??0)!=command.ExpectedVersion)return Conflict();
            if(prior?.ObservedAt>command.ObservedAt)return Invalid("The new observation must be at least as recent as the current evidence.");
            if(Convert.ToInt32(db.Scalar("""
                SELECT COUNT(*) FROM pilot_qualification_evidence
                WHERE tenant=$p0 AND profile=$p1 AND deployment=$p2 AND release=$p3 AND recorded_at>$p4
                """,actor.Tenant,profile,deployment,release,now-3600))>=60)
                return DemoReply.Reject(429,"Pilot qualification evidence rate limit reached.");
            var item=new PilotEvidence(command.Gate,command.ExpectedVersion+1,command.Reference!,command.Digest!.ToLowerInvariant(),
                command.Outcome!,command.ObservedAt,command.Summary!.Trim(),actor.UserId!,now,null,null,null,null);
            db.Execute("""
                INSERT INTO pilot_qualification_evidence (tenant,profile,deployment,release,gate,version,reference,digest,outcome,observed_at,summary,recorder,recorded_at)
                VALUES ($p0,$p1,$p2,$p3,$p4,$p5,$p6,$p7,$p8,$p9,$p10,$p11,$p12)
                """,actor.Tenant,profile,deployment,release,item.Gate,item.Version,item.Reference,item.Digest,item.Outcome,item.ObservedAt,item.Summary,item.Recorder,item.RecordedAt);
            return DemoReply.Created(item);
        });
    }

    internal DemoReply Review(DemoActor actor,ReviewPilotEvidence command)
    {
        if(!HasScope(actor)||!actor.IsAutomationReviewer)return Denied();
        if(!configured||!Gates.Any(g=>g.Id==command.Gate)||command.ExpectedVersion<1||command.Decision is not ("accept" or "reject")||!Text(command.Note))
            return Invalid("Choose an evidence decision and record the independent review rationale.");
        return sql.Write(db=>
        {
            var item=History(db,actor.Tenant,command.Gate).FirstOrDefault();
            if(item is null)return Hidden();
            if(item.Recorder==actor.UserId)return DemoReply.Reject(403,"A separate reviewer must review the recorded evidence.");
            if(item.Version!=command.ExpectedVersion||item.ReviewDecision is not null)return Conflict();
            var reviewed=clock.GetUtcNow().ToUnixTimeSeconds();
            db.Execute("""
                UPDATE pilot_qualification_evidence SET review_decision=$p6,reviewer=$p7,review_note=$p8,reviewed_at=$p9
                WHERE tenant=$p0 AND profile=$p1 AND deployment=$p2 AND release=$p3 AND gate=$p4 AND version=$p5 AND review_decision IS NULL
                """,actor.Tenant,profile,deployment,release,item.Gate,item.Version,command.Decision,actor.UserId,command.Note!.Trim(),reviewed);
            return DemoReply.Ok(item with {ReviewDecision=command.Decision,Reviewer=actor.UserId,ReviewNote=command.Note.Trim(),ReviewedAt=reviewed});
        });
    }
}
