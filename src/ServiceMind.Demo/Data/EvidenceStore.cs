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
        if (!actor.IsOperator) return DemoReply.Reject(403, "The demo training fixture requires the operator.");
        var plan = Load(session, actor.Tenant, id);
        if (plan is null) return Hidden();
        if (plan.Owner != "maya" || plan.State != "approved")
            return DemoReply.Reject(409, "Internal completion is available for Maya’s approved plan.");
        if (session.Scalar("""
            SELECT 1 FROM tasks WHERE tenant=$p0 AND plan=$p1 AND kind='training' AND state='ready'
            """, plan.Tenant, plan.Id) is null)
            return DemoReply.Reject(409, "Wait for the course assignment before recording completion.");
        if (!TrainingCurrent(session, plan))
            StoreEvidence(session, plan, "internal training fixture", Now + 3600);
        return DemoReply.Ok(View(session, plan));
    });

    internal DemoReply CreateChallenge(DemoActor actor, string id) => sql.Write(session =>
    {
        var plan = LoadOwned(session, actor, id);
        if (plan is null || plan.Owner != "daniel") return Hidden();
        if (plan.State is not ("approved" or "pending-review"))
            return DemoReply.Reject(409, "Confirm Daniel’s terms before presenting evidence.");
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
        if (plan is null || plan.Owner != "daniel" || plan.State is not ("approved" or "pending-review"))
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
