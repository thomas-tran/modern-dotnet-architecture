using System.Security.Cryptography;

namespace ServiceMind.Demo;

public sealed partial class DemoStore
{
    private static bool TrainingCurrent(Sql.Session session, PlanRow plan) => session.Scalar("""
        SELECT 1 FROM training_receipts WHERE tenant=$p0 AND plan=$p1 AND revision=$p2
        AND account=$p3 AND expires>$p4
        """, plan.Tenant, plan.Id, plan.Revision, plan.Owner, Now) is not null;

    internal DemoReply CompleteInternalTraining(DemoActor actor, string id) => sql.Write(session =>
    {
        if (!actor.IsTrainer) return DemoReply.Reject(403, "Training completion requires a training verifier.");
        var plan = Load(session, actor.Tenant, id);
        if (plan is null) return Hidden();
        if (plan.Contractor || plan.State != "approved")
            return DemoReply.Reject(409, "Internal completion requires a current approved staff plan.");
        if (session.Scalar("""
            SELECT 1 FROM tasks WHERE tenant=$p0 AND plan=$p1 AND kind='training' AND state='ready'
            """, plan.Tenant, plan.Id) is null)
            return DemoReply.Reject(409, "Wait for the course assignment before recording completion.");
        if (!TrainingCurrent(session, plan))
            StoreEvidence(session, plan, actor.IsFixture ? "internal training fixture" : "directory:" + actor.UserId, Now + 3600);
        return DemoReply.Ok(View(session, plan));
    });

    internal DemoReply CreateChallenge(DemoActor actor, string id) => sql.Write(session =>
    {
        var plan = LoadOwned(session, actor, id);
        if (plan is null || !plan.Contractor) return Hidden();
        if (plan.State is not ("approved" or "pending-review"))
            return DemoReply.Reject(409, "Confirm the terms of your plan before presenting evidence.");
        var nonce = Convert.ToHexString(RandomNumberGenerator.GetBytes(24));
        var expires = Now + 120;
        session.Execute("INSERT INTO challenges VALUES ($p0,$p1,$p2,$p3,$p4,$p5,NULL)",
            nonce, plan.Tenant, plan.Id, plan.Owner, plan.Revision, expires);
        return DemoReply.Created(new EvidenceChallenge(nonce, plan.Revision, expires));
    });

    internal EvidenceChallenge? PendingChallenge(DemoActor actor, string id, string? nonce) =>
        sql.Read(session => LoadChallenge(session, actor, id, nonce));

    private static EvidenceChallenge? LoadChallenge(Sql.Session session, DemoActor actor, string id, string? nonce)
    {
        var plan = LoadOwned(session, actor, id);
        if (plan is null || !plan.Contractor || plan.State is not ("approved" or "pending-review"))
            return null;
        return session.Query("""
            SELECT nonce,revision,expires FROM challenges
            WHERE nonce=$p0 AND tenant=$p1 AND plan=$p2 AND account=$p3 AND revision=$p4
            AND expires>$p5 AND consumed IS NULL
            """, row => new EvidenceChallenge(row.GetString(0), row.GetInt32(1), row.GetInt64(2)),
            nonce, plan.Tenant, plan.Id, plan.Owner, plan.Revision, Now).SingleOrDefault();
    }

    internal DemoReply AcceptEvidence(DemoActor actor, string id, string nonce, long expires) => sql.Write(session =>
    {
        var challenge = LoadChallenge(session, actor, id, nonce);
        if (challenge is null || expires <= Now)
            return DemoReply.Reject(409, "The challenge, plan revision or evidence is no longer current.");
        var plan = LoadOwned(session, actor, id)!;
        if (session.Execute("""
            UPDATE challenges SET consumed=$p1 WHERE nonce=$p0 AND consumed IS NULL AND expires>$p1
            """, nonce, Now) != 1)
            return DemoReply.Reject(409, "The challenge was already consumed or expired.");
        StoreEvidence(session, plan, "verified SD-JWT", expires);
        return DemoReply.Ok(new
        {
            plan.Id, plan.Revision, verified = true, course = "inventory-safe-development",
            disclosed = new[] { "course", "trainingPassed" }, expiresAt = expires
        });
    });

    internal TrainingWork? NextTrainingCheck(TimeSpan interval) => sql.Write(session =>
    {
        var upcoming = session.Query("""
            SELECT p.tenant,p.id,p.owner,p.revision
            FROM plans p JOIN plan_authority a ON p.tenant=a.tenant AND p.id=a.plan
            JOIN tasks t ON p.tenant=t.tenant AND p.id=t.plan AND t.kind='training' AND t.state='ready'
            LEFT JOIN training_checks c ON c.tenant=p.tenant AND c.plan=p.id AND c.revision=p.revision
            WHERE p.state='approved' AND a.contractor=0 AND (c.next_check IS NULL OR c.next_check <= $p0)
            AND NOT EXISTS (SELECT 1 FROM training_receipts r WHERE r.tenant=p.tenant AND r.plan=p.id
                AND r.revision=p.revision AND r.expires>$p0)
            ORDER BY COALESCE(c.next_check,0),p.changed LIMIT 1
            """, row => new TrainingWork(row.GetString(0), row.GetString(1), row.GetString(2), row.GetInt32(3)),
            Now).SingleOrDefault();
        if (upcoming is null) return null;
        session.Execute("""
            INSERT INTO training_checks VALUES ($p0,$p1,$p2,$p3)
            ON CONFLICT(tenant,plan,revision) DO UPDATE SET next_check=excluded.next_check
            """, upcoming.Tenant, upcoming.Plan, upcoming.Revision, Now + (long)interval.TotalSeconds);
        return upcoming;
    });

    internal void RecordCourseCompletion(TrainingWork work) => sql.Write(session =>
    {
        var plan = Load(session, work.Tenant, work.Plan);
        if (plan is { State: "approved", Contractor: false } && plan.Owner == work.Owner &&
            plan.Revision == work.Revision && !TrainingCurrent(session, plan))
            StoreEvidence(session, plan, "verified Moodle completion", Now + 3600);
        return 0;
    });

    private static void StoreEvidence(Sql.Session session, PlanRow plan, string source, long expires)
    {
        session.Execute("""
            INSERT INTO training_receipts VALUES ($p0,$p1,$p2,$p3,$p4,$p5,$p6)
            ON CONFLICT(tenant,plan,revision) DO UPDATE SET source=excluded.source,
                accepted=excluded.accepted,expires=excluded.expires
            """, plan.Tenant, plan.Id, plan.Revision, plan.Owner, source, Now, expires);
        Stage(session, plan, "TrainingVerified", "The current plan revision has completion evidence for the Inventory course.");
    }
}
