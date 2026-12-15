using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace ServiceMind.Demo;

public sealed partial class DemoStore(string file)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private static readonly string[] TaskKinds = ["repository", "database", "tools", "workspace", "training"];
    private readonly Sql sql = new(file);
    private static long Now => DateTimeOffset.UtcNow.ToUnixTimeSeconds();

    internal void Initialise() => sql.Write(session => session.Execute("""
        CREATE TABLE IF NOT EXISTS plans (
            tenant TEXT NOT NULL, id TEXT NOT NULL, owner TEXT NOT NULL, ticket TEXT NOT NULL,
            state TEXT NOT NULL, revision INTEGER NOT NULL, days INTEGER, reuse_database INTEGER NOT NULL,
            decision TEXT, candidate TEXT NOT NULL, changed INTEGER NOT NULL,
            PRIMARY KEY (tenant,id));
        CREATE TABLE IF NOT EXISTS revisions (
            tenant TEXT NOT NULL, plan TEXT NOT NULL, revision INTEGER NOT NULL, days INTEGER NOT NULL,
            reuse_database INTEGER NOT NULL, PRIMARY KEY (tenant,plan,revision),
            FOREIGN KEY (tenant,plan) REFERENCES plans(tenant,id));
        CREATE TABLE IF NOT EXISTS approval_receipts (
            tenant TEXT NOT NULL, plan TEXT NOT NULL, reviewer TEXT NOT NULL, retry_key TEXT NOT NULL,
            revision INTEGER NOT NULL, decision TEXT NOT NULL, approved_at INTEGER NOT NULL,
            PRIMARY KEY (tenant,plan,reviewer,retry_key),
            FOREIGN KEY (tenant,plan,revision) REFERENCES revisions(tenant,plan,revision));
        CREATE TABLE IF NOT EXISTS tasks (
            tenant TEXT NOT NULL, plan TEXT NOT NULL, kind TEXT NOT NULL, operation TEXT NOT NULL UNIQUE,
            state TEXT NOT NULL, reference TEXT, attributable INTEGER NOT NULL DEFAULT 0,
            release_key TEXT, detail TEXT,
            PRIMARY KEY (tenant,plan,kind), FOREIGN KEY (tenant,plan) REFERENCES plans(tenant,id));
        CREATE TABLE IF NOT EXISTS outbox (
            seq INTEGER PRIMARY KEY, id TEXT NOT NULL UNIQUE, tenant TEXT NOT NULL, plan TEXT NOT NULL,
            kind TEXT NOT NULL, detail TEXT NOT NULL, created INTEGER NOT NULL, relayed INTEGER,
            FOREIGN KEY (tenant,plan) REFERENCES plans(tenant,id));
        CREATE TABLE IF NOT EXISTS deliveries (
            seq INTEGER NOT NULL, recipient TEXT NOT NULL, completed INTEGER,
            PRIMARY KEY (seq,recipient), FOREIGN KEY (seq) REFERENCES outbox(seq));
        CREATE TABLE IF NOT EXISTS timeline (
            seq INTEGER PRIMARY KEY, FOREIGN KEY (seq) REFERENCES outbox(seq));
        CREATE TABLE IF NOT EXISTS notifications (
            seq INTEGER PRIMARY KEY, FOREIGN KEY (seq) REFERENCES outbox(seq));
        CREATE TABLE IF NOT EXISTS grants (
            tenant TEXT NOT NULL, plan TEXT NOT NULL, account TEXT NOT NULL,
            expires INTEGER NOT NULL, revoked INTEGER NOT NULL,
            PRIMARY KEY (tenant,plan,account), FOREIGN KEY (tenant,plan) REFERENCES plans(tenant,id));
        CREATE TABLE IF NOT EXISTS challenges (
            nonce TEXT PRIMARY KEY NOT NULL, tenant TEXT NOT NULL, plan TEXT NOT NULL, account TEXT NOT NULL,
            revision INTEGER NOT NULL, expires INTEGER NOT NULL, consumed INTEGER,
            FOREIGN KEY (tenant,plan,revision) REFERENCES revisions(tenant,plan,revision));
        CREATE TABLE IF NOT EXISTS training_receipts (
            tenant TEXT NOT NULL, plan TEXT NOT NULL, revision INTEGER NOT NULL,
            account TEXT NOT NULL, source TEXT NOT NULL, accepted INTEGER NOT NULL, expires INTEGER NOT NULL,
            PRIMARY KEY (tenant,plan,revision), FOREIGN KEY (tenant,plan,revision) REFERENCES revisions(tenant,plan,revision));
        CREATE TABLE IF NOT EXISTS resource_expiries (
            operation TEXT PRIMARY KEY NOT NULL, due INTEGER NOT NULL, processed INTEGER,
            FOREIGN KEY (operation) REFERENCES tasks(operation));
        CREATE INDEX IF NOT EXISTS expiries_due ON resource_expiries(processed,due);
        CREATE TABLE IF NOT EXISTS controls (
            id INTEGER PRIMARY KEY CHECK (id=1), pause_relay INTEGER NOT NULL,
            pause_timeline INTEGER NOT NULL, pause_provider INTEGER NOT NULL, lose_next INTEGER NOT NULL);
        INSERT OR IGNORE INTO controls VALUES (1,0,0,0,0);
        CREATE INDEX IF NOT EXISTS outbox_waiting ON outbox(relayed,seq);
        CREATE INDEX IF NOT EXISTS deliveries_waiting ON deliveries(completed,seq);
        CREATE INDEX IF NOT EXISTS tasks_state ON tasks(state,tenant,plan);
        """));

    internal static bool ValidId(string? id) => id is { Length: > 0 and <= 64 }
        && id.All(c => char.IsAsciiLetterOrDigit(c) || c == '-');

    internal object List(DemoActor actor) => sql.Read(session =>
    {
        if (actor.Kind != Sinew.CallerKind.User) return Array.Empty<object>();
        var filter = actor.IsReviewer || actor.IsOperator ? 1 : 0;
        return session.Query("""
            SELECT id,owner,state,revision FROM plans
            WHERE tenant=$p0 AND ($p1=1 OR owner=$p2) ORDER BY changed DESC,id
            """, row => (object)new
        {
            id = row.GetString(0), owner = row.GetString(1), state = row.GetString(2), revision = row.GetInt32(3)
        }, actor.Tenant, filter, actor.UserId).ToArray();
    });

    internal DemoReply Submit(DemoActor actor, SubmitPlan input, Candidate candidate) => sql.Write(session =>
    {
        var prior = Load(session, actor.Tenant, input.Id);
        if (prior is not null)
        {
            if (prior.Owner != actor.UserId) return Hidden();
            return prior.Ticket == input.Ticket ? DemoReply.Ok(View(session, prior))
                : DemoReply.Reject(409, "That plan identifier already has a different ticket.");
        }

        session.Execute("""
            INSERT INTO plans VALUES ($p0,$p1,$p2,$p3,'draft',0,NULL,0,NULL,$p4,$p5)
            """, actor.Tenant, input.Id, actor.UserId, input.Ticket, JsonSerializer.Serialize(candidate, Json), Now);
        var plan = Load(session, actor.Tenant, input.Id)!;
        Stage(session, plan, "PlanSubmitted", "The employee saved an onboarding ticket.");
        return DemoReply.Created(View(session, plan));
    });

    internal DemoReply Read(DemoActor actor, string id, bool progressOnly = false) => sql.Read(session =>
    {
        var plan = Load(session, actor.Tenant, id);
        if (plan is null) return Hidden();
        if (actor.Kind == Sinew.CallerKind.Agent)
        {
            if (actor.ServiceId != "assistant" || actor.ActingFor != plan.Owner || !HasGrant(session, plan))
                return Hidden();
            return DemoReply.Ok(ProgressView(session, plan));
        }
        if (plan.Owner != actor.UserId && !actor.IsReviewer && !actor.IsOperator) return Hidden();
        return DemoReply.Ok(progressOnly ? ProgressView(session, plan) : View(session, plan));
    });

    private static object ProgressView(Sql.Session session, PlanRow plan)
    {
        var tasks = Tasks(session, plan);
        var training = TrainingCurrent(session, plan);
        return new
        {
            plan.Id, plan.State, plan.Revision,
            progress = Progress(plan, tasks, training),
            tasks = tasks.Select(task => new { task.Kind, state = VisibleState(plan, task, training) })
        };
    }

    internal DemoReply Confirm(DemoActor actor, ConfirmPlan input) => sql.Write(session =>
    {
        var plan = LoadOwned(session, actor, input.Id);
        if (plan is null) return Hidden();
        if (input.Days is < 1 or > 7)
            return DemoReply.Reject(400, "Inventory databases are available for one to seven days.");
        if (input.ReuseDatabase && (plan.Owner != "maya" || input.Days > 3))
            return DemoReply.Reject(400, "The existing Inventory database is available only to Maya for up to three days.");
        if (plan.Revision != input.ExpectedRevision || plan.State is not ("draft" or "pending-review"))
            return Conflict();
        if (plan.Days == input.Days && plan.ReuseDatabase == input.ReuseDatabase)
            return DemoReply.Ok(View(session, plan));

        var revision = plan.Revision + 1;
        session.Execute("INSERT INTO revisions VALUES ($p0,$p1,$p2,$p3,$p4)",
            plan.Tenant, plan.Id, revision, input.Days, input.ReuseDatabase);
        session.Execute("""
            UPDATE plans SET state='pending-review',revision=$p2,days=$p3,reuse_database=$p4,changed=$p5
            WHERE tenant=$p0 AND id=$p1
            """, plan.Tenant, plan.Id, revision, input.Days, input.ReuseDatabase, Now);
        var updated = Load(session, plan.Tenant, plan.Id)!;
        Stage(session, updated, "TermsConfirmed", $"The employee confirmed revision {revision} for {input.Days} database days.");
        return DemoReply.Ok(View(session, updated));
    });

    internal DemoReply Approve(DemoActor actor, ApprovePlan input) => sql.Write(session =>
    {
        if (!actor.IsReviewer) return DemoReply.Reject(403, "Approval requires the assigned human reviewer.");
        var plan = Load(session, actor.Tenant, input.Id);
        if (plan is null) return Hidden();
        if (actor.UserId == plan.Owner) return DemoReply.Reject(403, "The requester cannot approve their own plan.");
        if (input.RetryKey.Length is < 1 or > 96)
            return DemoReply.Reject(400, "Send an Idempotency-Key of at most 96 characters.");
        var receipt = session.Query("""
            SELECT revision,decision,approved_at FROM approval_receipts
            WHERE tenant=$p0 AND plan=$p1 AND reviewer=$p2 AND retry_key=$p3
            """, row => new ApprovalView(plan.Id, row.GetInt32(0), row.GetString(1), row.GetInt64(2)),
            plan.Tenant, plan.Id, actor.UserId, input.RetryKey).SingleOrDefault();
        if (receipt is not null)
            return receipt.Revision == input.ExpectedRevision
                ? DemoReply.Ok(receipt) : DemoReply.Reject(409, "The retry key belongs to a different revision.");

        var decision = Guid.NewGuid().ToString("N");
        var now = Now;
        if (session.Execute("""
            UPDATE plans SET state='approved',decision=$p3,changed=$p4
            WHERE tenant=$p0 AND id=$p1 AND revision=$p2 AND state='pending-review'
            """, plan.Tenant, plan.Id, input.ExpectedRevision, decision, now) != 1)
            return Conflict();

        session.Execute("INSERT INTO approval_receipts VALUES ($p0,$p1,$p2,$p3,$p4,$p5,$p6)",
            plan.Tenant, plan.Id, actor.UserId, input.RetryKey, plan.Revision, decision, now);
        foreach (var kind in TaskKinds)
            session.Execute("""
                INSERT INTO tasks(tenant,plan,kind,operation,state) VALUES ($p0,$p1,$p2,$p3,'retained')
                """, plan.Tenant, plan.Id, kind, Guid.NewGuid().ToString("N"));
        Stage(session, plan, "LaunchPlan", "The approved task ledger is ready for dispatch.");
        Stage(session, plan, "PlanApproved", $"Priya approved revision {plan.Revision}.");
        return DemoReply.Ok(new ApprovalView(plan.Id, plan.Revision, decision, now));
    });

    internal DemoReply Cancel(DemoActor actor, CancelPlan input) => sql.Write(session =>
    {
        var plan = LoadOwned(session, actor, input.Id);
        if (plan is null) return Hidden();
        if (plan.Revision != input.ExpectedRevision) return Conflict();
        if (plan.State == "cancelled") return DemoReply.Ok(View(session, plan));
        session.Execute("UPDATE plans SET state='cancelled',changed=$p2 WHERE tenant=$p0 AND id=$p1",
            plan.Tenant, plan.Id, Now);
        session.Execute("""
            UPDATE tasks SET state=CASE
                WHEN state IN ('retained','queued') THEN 'cancelled'
                WHEN state='ready' AND attributable=1 AND kind<>'training' THEN 'release-pending'
                WHEN state='ready' THEN 'preserved'
                ELSE state END
            WHERE tenant=$p0 AND plan=$p1
            """, plan.Tenant, plan.Id);
        Stage(session, plan, "PlanCancelled", "The employee cancelled the plan. Any outstanding effects are tracked separately.");
        return DemoReply.Ok(View(session, Load(session, plan.Tenant, plan.Id)!));
    });

    internal DemoReply SetGrant(DemoActor actor, string id, bool enabled) => sql.Write(session =>
    {
        var plan = LoadOwned(session, actor, id);
        if (plan is null || plan.Owner != "maya") return Hidden();
        session.Execute("""
            INSERT INTO grants VALUES ($p0,$p1,$p2,$p3,$p4)
            ON CONFLICT(tenant,plan,account) DO UPDATE SET expires=excluded.expires,revoked=excluded.revoked
            """, plan.Tenant, plan.Id, plan.Owner, Now + 600, !enabled);
        return DemoReply.Ok(new { enabled, durationMinutes = 10 });
    });

    private static bool HasGrant(Sql.Session session, PlanRow plan) => session.Scalar("""
        SELECT 1 FROM grants WHERE tenant=$p0 AND plan=$p1 AND account=$p2 AND revoked=0 AND expires>$p3
        """, plan.Tenant, plan.Id, plan.Owner, Now) is not null;

    private static PlanRow? LoadOwned(Sql.Session session, DemoActor actor, string id)
    {
        var plan = Load(session, actor.Tenant, id);
        return actor.IsEmployee && plan?.Owner == actor.UserId ? plan : null;
    }

    private static PlanRow? Load(Sql.Session session, string tenant, string id) => session.Query("""
        SELECT tenant,id,owner,ticket,state,revision,days,reuse_database,decision,candidate
        FROM plans WHERE tenant=$p0 AND id=$p1
        """, row => new PlanRow(row.GetString(0), row.GetString(1), row.GetString(2), row.GetString(3),
        row.GetString(4), row.GetInt32(5), row.IsDBNull(6) ? null : row.GetInt32(6), row.GetBoolean(7),
        Optional(row, 8), row.GetString(9)), tenant, id).SingleOrDefault();

    private static List<TaskRow> Tasks(Sql.Session session, PlanRow plan) => session.Query("""
        SELECT kind,operation,state,reference,attributable,release_key,detail
        FROM tasks WHERE tenant=$p0 AND plan=$p1 ORDER BY rowid
        """, ReadTask, plan.Tenant, plan.Id);

    private static TaskRow ReadTask(SqliteDataReader row) => new(row.GetString(0), row.GetString(1),
        row.GetString(2), Optional(row, 3), row.GetBoolean(4), Optional(row, 5), Optional(row, 6));

    private static string? Optional(SqliteDataReader row, int column) => row.IsDBNull(column) ? null : row.GetString(column);

    private static object View(Sql.Session session, PlanRow plan)
    {
        var tasks = Tasks(session, plan);
        var training = TrainingCurrent(session, plan);
        return new
        {
            plan.Id, plan.Owner, plan.Ticket, plan.State, plan.Revision, plan.Days, plan.ReuseDatabase,
            plan.Decision, trainingCurrent = training, assistantGrant = HasGrant(session, plan),
            candidate = JsonSerializer.Deserialize<Candidate>(plan.Candidate, Json),
            progress = Progress(plan, tasks, training),
            tasks = tasks.Select(task => new
            {
                task.Kind, task.Operation, state = VisibleState(plan, task, training),
                task.Reference, task.Attributable, task.Detail
            }),
            timeline = History(session, plan, "timeline"),
            notifications = History(session, plan, "notifications")
        };
    }

    private static object History(Sql.Session session, PlanRow plan, string table) => session.Query($"""
        SELECT m.kind,m.detail,m.created FROM outbox m JOIN {table} h ON m.seq=h.seq
        WHERE m.tenant=$p0 AND m.plan=$p1 ORDER BY m.seq DESC LIMIT 40
        """, row => new { kind = row.GetString(0), detail = row.GetString(1), time = row.GetInt64(2) },
        plan.Tenant, plan.Id);

    private static bool NeedsTraining(PlanRow plan, TaskRow task) =>
        task.Kind is "repository" or "workspace" || (plan.Owner == "daniel" && task.Kind == "database");

    private static string VisibleState(PlanRow plan, TaskRow task, bool training) =>
        task.State == "queued" && NeedsTraining(plan, task) && !training ? "waiting-training" : task.State;

    private static string Progress(PlanRow plan, List<TaskRow> tasks, bool training)
    {
        if (plan.State == "cancelled")
            return tasks.Any(task => task.State is "running" or "uncertain" or "release-pending")
                ? "cancelled-cleanup-pending" : "cancelled-settled";
        if (plan.State != "approved") return plan.State;
        if (tasks.Count == TaskKinds.Length && tasks.All(task => task.State == "ready")) return "complete";
        if (tasks.Any(task => task.State == "uncertain")) return "reconciling";
        if (tasks.Any(task => VisibleState(plan, task, training) == "waiting-training")) return "waiting-training";
        if (tasks.Any(task => task.State is "released" or "cancelled")) return "needs-attention";
        return tasks.Any(task => task.State == "ready") ? "partial" : "awaiting-fulfilment";
    }

    private static DemoReply Hidden() => DemoReply.Reject(404, "Plan is unavailable to this caller.");
    private static DemoReply Conflict() => DemoReply.Reject(409, "The displayed revision is no longer current. Open the plan and review the current terms.");

    private static void Stage(Sql.Session session, PlanRow plan, string kind, string detail) =>
        session.Execute("INSERT INTO outbox(id,tenant,plan,kind,detail,created) VALUES ($p0,$p1,$p2,$p3,$p4,$p5)",
            Guid.NewGuid().ToString("N"), plan.Tenant, plan.Id, kind, detail, Now);

    private sealed record ApprovalView(string Id, int Revision, string DecisionId, long ApprovedAt);
}
