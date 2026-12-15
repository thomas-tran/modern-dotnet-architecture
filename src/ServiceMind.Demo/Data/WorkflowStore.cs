using Sinew.Store.PostgreSql;

namespace ServiceMind.Demo;

public sealed partial class DemoStore
{
    internal ControlInput Controls() => sql.Read(ReadControls);

    private static ControlInput ReadControls(Sql.Session session) =>
        session.Query("SELECT pause_relay,pause_timeline,pause_provider,lose_next FROM controls",
            row => new ControlInput(row.GetInt32(0) != 0, row.GetInt32(1) != 0, row.GetInt32(2) != 0,
                row.GetInt32(3) != 0, row.GetInt32(3) == 2)).Single();

    internal DemoReply SetControls(DemoActor actor, ControlInput controls)
    {
        if (!actor.IsOperator) return DemoReply.Reject(403, "Only the demo operator can change delivery controls.");
        return sql.Write(session =>
        {
            session.Execute("UPDATE controls SET pause_relay=$p0,pause_timeline=$p1,pause_provider=$p2,lose_next=$p3",
                controls.PauseRelay, controls.PauseTimeline, controls.PauseProvider,
                controls.LoseNextReply ? controls.PauseAfterLostReply ? 2 : 1 : 0);
            return DemoReply.Ok(controls);
        });
    }

    internal bool TakeLostReply() => sql.Write(session =>
        session.Execute("""
            UPDATE controls SET pause_provider=CASE WHEN lose_next=2 THEN 1 ELSE pause_provider END,
                lose_next=0 WHERE lose_next<>0
            """) == 1);

    internal bool RelayNext() => sql.Write(session =>
    {
        if (ReadControls(session).PauseRelay) return false;
        var message = session.Query("SELECT seq,kind FROM outbox WHERE relayed IS NULL ORDER BY seq LIMIT 1",
            row => (Seq: row.GetInt64(0), Kind: row.GetString(1))).SingleOrDefault();
        if (message.Seq == 0) return false;
        foreach (var recipient in Recipients(message.Kind))
            session.Execute("INSERT INTO deliveries(seq,recipient) VALUES ($p0,$p1)", message.Seq, recipient);
        session.Execute("UPDATE outbox SET relayed=$p1 WHERE seq=$p0", message.Seq, Now);
        return true;
    });

    internal bool DeliverNext() => sql.Write(session =>
    {
        var entry = session.Query("""
            SELECT o.seq,d.recipient,o.tenant,o.plan FROM deliveries d JOIN outbox o ON o.seq=d.seq
            WHERE d.completed IS NULL AND ($p0=0 OR d.recipient<>'timeline')
            ORDER BY o.seq,d.recipient LIMIT 1
            """, row => (Seq: row.GetInt64(0), Recipient: row.GetString(1), Tenant: row.GetString(2),
            Plan: row.GetString(3)), ReadControls(session).PauseTimeline).SingleOrDefault();
        if (entry.Seq == 0) return false;
        CompleteDelivery(session, entry.Seq, entry.Recipient, entry.Tenant, entry.Plan);
        return true;
    });

    internal static string[] Recipients(string kind) => kind switch
    {
        "LaunchPlan" => ["coordinator"],
        "PlanApproved" or "PlanCancelled" => ["timeline", "notifications"],
        _ => ["timeline"]
    };

    internal void ConsumeBrokerDelivery(PostgreSqlStoreTransaction transaction, string tenant, string messageId,
        string recipient)
    {
        var session = new Sql.Session(transaction.Connection, transaction.Transaction);
        var entry = session.Query("""
            SELECT o.seq,o.plan,d.completed FROM deliveries d JOIN outbox o ON o.seq=d.seq
            WHERE o.tenant=$p0 AND o.id=$p1 AND d.recipient=$p2 FOR UPDATE OF d
            """, row => (Sequence: row.GetInt64(0), Plan: row.GetString(1), Complete: !row.IsDBNull(2)),
            tenant, messageId, recipient).SingleOrDefault();
        if (entry.Sequence == 0)
            throw new InvalidDataException("Delivery does not match a retained application message.");
        if (!entry.Complete)
            CompleteDelivery(session, entry.Sequence, recipient, tenant, entry.Plan);
    }

    private static void CompleteDelivery(Sql.Session session, long sequence, string recipient, string tenant, string plan)
    {
        switch (recipient)
        {
            case "timeline":
                session.Execute("INSERT INTO timeline VALUES ($p0)", sequence);
                break;
            case "notifications":
                session.Execute("INSERT INTO notifications VALUES ($p0)", sequence);
                break;
            case "coordinator":
                session.Execute("""
                    UPDATE tasks SET state='queued' WHERE tenant=$p0 AND plan=$p1 AND state='retained'
                    AND EXISTS (SELECT 1 FROM plans WHERE tenant=$p0 AND id=$p1 AND state='approved')
                    """, tenant, plan);
                break;
            default:
                throw new InvalidDataException("Unregistered delivery recipient.");
        }
        session.Execute("UPDATE deliveries SET completed=$p2 WHERE seq=$p0 AND recipient=$p1",
            sequence, recipient, Now);
    }

    internal TaskWork? NextProviderWork() => sql.Write<TaskWork?>(session =>
    {
        if (ReadControls(session).PauseProvider) return null;
        var next = session.Query("""
            SELECT t.tenant,t.plan,t.kind,t.operation,t.state,t.reference,t.attributable,t.release_key,t.detail
            FROM tasks t JOIN plans p ON p.tenant=t.tenant AND p.id=t.plan
            LEFT JOIN plan_authority a ON a.tenant=p.tenant AND a.plan=p.id
            WHERE NOT EXISTS (SELECT 1 FROM provider_retry retry
                WHERE retry.operation=t.operation AND retry.next_attempt>$p0)
            AND (t.state IN ('release-pending','running','uncertain')
               OR (t.state='queued' AND p.state='approved' AND (
                   (t.kind NOT IN ('repository','workspace') AND (COALESCE(a.contractor, CASE WHEN p.owner='daniel' THEN 1 ELSE 0 END)=0 OR t.kind<>'database'))
                   OR EXISTS (SELECT 1 FROM training_receipts r WHERE r.tenant=t.tenant AND r.plan=t.plan
                       AND r.revision=p.revision AND r.account=p.owner AND r.expires>$p0))))
            ORDER BY CASE t.state WHEN 'release-pending' THEN 0 WHEN 'uncertain' THEN 1 WHEN 'running' THEN 1 ELSE 2 END,
                p.changed, t.plan, CASE t.kind WHEN 'repository' THEN 0 WHEN 'database' THEN 1
                    WHEN 'tools' THEN 2 WHEN 'workspace' THEN 3 ELSE 4 END LIMIT 1
            """, row => (Tenant: row.GetString(0), Id: row.GetString(1), Task: new TaskRow(
                row.GetString(2), row.GetString(3), row.GetString(4), Optional(row, 5),
                row.GetInt32(6) != 0, Optional(row, 7), Optional(row, 8))), Now).SingleOrDefault();
        if (next.Task is null) return null;
        var plan = Load(session, next.Tenant, next.Id)!;
        var task = next.Task;
        var mayStart = plan.State == "approved" && (!NeedsTraining(plan, task) || TrainingCurrent(session, plan));
        if (task.State == "queued")
            session.Execute("UPDATE tasks SET state='running' WHERE operation=$p0", task.Operation);
        return new TaskWork(plan, task, mayStart);
    });

    internal void RecordUncertain(TaskWork work) => sql.Write(session =>
    {
        session.Execute("UPDATE tasks SET state='uncertain',detail=$p1 WHERE operation=$p0",
            work.Task.Operation, "The provider reply was lost. Recovery will look up the original operation.");
        Stage(session, work.Plan, "ProviderReplyLost", $"Reply lost for {work.Task.Kind}. The original operation remains open.");
        return 0;
    });

    internal void RecordProviderFailure(TaskWork work) => sql.Write(session =>
    {
        var row = session.Query("SELECT failures FROM provider_retry WHERE operation=$p0",
            reader => reader.GetInt32(0), work.Task.Operation).SingleOrDefault();
        var failures = Math.Min(row + 1, 11);
        session.Execute("""
            INSERT INTO provider_retry VALUES ($p0,$p1,$p2)
            ON CONFLICT(operation) DO UPDATE SET next_attempt=excluded.next_attempt,failures=excluded.failures
            """, work.Task.Operation, Now + Math.Min(300, 1 << failures), failures);
        if (session.Execute("""
            UPDATE tasks SET state='uncertain',detail='Awaiting provider reconciliation.'
            WHERE operation=$p0 AND state='running'
            """, work.Task.Operation) != 0)
            Stage(session, work.Plan, "ProviderUncertain", $"The {work.Task.Kind} result is awaiting reconciliation.");
        return 0;
    });

    internal void RecordProviderOutcome(TaskWork work, ProviderResult? result) => sql.Write(session =>
    {
        session.Execute("DELETE FROM provider_retry WHERE operation=$p0", work.Task.Operation);
        var plan = Load(session, work.Plan.Tenant, work.Plan.Id)!;
        if (result is null)
        {
            var state = plan.State == "cancelled" ? "cancelled" : "queued";
            return session.Execute("UPDATE tasks SET state=$p1,detail=NULL WHERE operation=$p0", work.Task.Operation, state);
        }

        var accepted = plan.State == "approved" &&
            (!NeedsTraining(plan, work.Task) || TrainingCurrent(session, plan));
        var next = result.Released ? "released" : accepted ? "ready" : result.Attributable ? "release-pending" : "preserved";
        var detail = result.Released ? "The provider confirmed that the original resource was released."
            : accepted ? work.Task.Kind == "training" ? "Course assignment recorded. Completion is checked separately."
                : result.Attributable ? "The provider confirmed the original allocation." : "Shared access or an existing resource was verified."
            : result.Attributable ? "The result was retained for release." : "Shared access or the existing resource remains available.";
        session.Execute("""
            UPDATE tasks SET state=$p1,reference=$p2,attributable=$p3,detail=$p4,
                release_key=CASE WHEN $p1='release-pending' THEN $p5 ELSE release_key END
            WHERE operation=$p0
            """, work.Task.Operation, next, result.Reference, result.Attributable, detail,
            ReleaseKey(work.Task.Operation));
        if (next == "ready" && result.Attributable && work.Task.Kind == "database")
            session.Execute("INSERT INTO resource_expiries VALUES ($p0,$p1,NULL)",
                work.Task.Operation, Now + plan.Days!.Value * 86400L);
        Stage(session, plan, "TaskOutcome", $"{work.Task.Kind}: {detail}");
        return 0;
    });

    internal DemoReply ExpireDatabase(DemoActor actor, string id) => sql.Write(session =>
    {
        if (!actor.IsOperator) return DemoReply.Reject(403, "Only the demo operator can advance a database expiry.");
        var changed = session.Execute("""
            UPDATE resource_expiries SET due=$p2
            WHERE processed IS NULL AND operation IN (
                SELECT operation FROM tasks WHERE tenant=$p0 AND plan=$p1 AND kind='database'
                AND state='ready' AND attributable=1)
            """, actor.Tenant, id, Now);
        return changed == 1 ? DemoReply.Ok(new { due = true })
            : DemoReply.Reject(409, "This plan has no active database created by the provider simulator.");
    });

    internal void EnqueueDueRelease() => sql.Write(session =>
    {
        var due = session.Query("""
            SELECT e.operation,t.tenant,t.plan FROM resource_expiries e JOIN tasks t ON t.operation=e.operation
            WHERE e.processed IS NULL AND e.due<=$p0 ORDER BY e.due,e.operation LIMIT 1
            """, row => (Operation: row.GetString(0), Tenant: row.GetString(1), Plan: row.GetString(2)), Now)
            .SingleOrDefault();
        if (due.Operation is null) return 0;
        session.Execute("UPDATE resource_expiries SET processed=$p1 WHERE operation=$p0", due.Operation, Now);
        if (session.Execute("""
            UPDATE tasks SET state='release-pending',release_key=$p1,detail='The temporary database expired.'
            WHERE operation=$p0 AND state='ready' AND attributable=1
            """, due.Operation, ReleaseKey(due.Operation)) == 1)
            Stage(session, Load(session, due.Tenant, due.Plan)!, "DatabaseExpired",
                "The database expired. Fulfilment will release the original resource.");
        return 0;
    });

    internal void RecordRelease(TaskWork work) => sql.Write(session =>
    {
        session.Execute("DELETE FROM provider_retry WHERE operation=$p0", work.Task.Operation);
        session.Execute("""
            UPDATE tasks SET state='released',release_key=$p1,detail='The exact provider resource was released.'
            WHERE operation=$p0 AND state='release-pending'
            """, work.Task.Operation, ReleaseKey(work.Task.Operation));
        Stage(session, work.Plan, "ResourceReleased", $"Released the plan’s {work.Task.Kind} resource.");
        return 0;
    });

    internal static string ReleaseKey(string operation) => $"release-{operation}";

    internal DemoReply ReadLedger(DemoActor actor, string id, ProviderSimulator? simulator)
    {
        var report = sql.Read(session =>
        {
            var plan = Load(session, actor.Tenant, id);
            if (plan is null) return null;
            return new
            {
                plan.Id, plan.State, plan.Decision, tasks = Tasks(session, plan),
                outbox = session.Query("""
                    SELECT m.id,m.kind,m.relayed,d.recipient,d.completed
                    FROM outbox m LEFT JOIN deliveries d ON d.seq=m.seq
                    WHERE m.tenant=$p0 AND m.plan=$p1 ORDER BY m.seq,d.recipient
                    """, row => new
                {
                    id = row.GetString(0), kind = row.GetString(1), relayed = !row.IsDBNull(2),
                    recipient = Optional(row, 3), completed = !row.IsDBNull(4)
                }, plan.Tenant, plan.Id)
            };
        });
        return report is null ? Hidden() : DemoReply.Ok(new
        {
            caseLedger = report,
            provider = simulator?.List(actor.Tenant, id)
        });
    }
}
