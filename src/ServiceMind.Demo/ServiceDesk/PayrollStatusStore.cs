using System.Data.Common;

namespace ServiceMind.Demo.ServiceDesk;

public sealed class PayrollStatusStore
{
    private readonly Sql sql;
    private readonly TimeProvider clock;

    internal PayrollStatusStore(Sql sql, TimeProvider clock) => (this.sql, this.clock) = (sql, clock);

    internal void Initialise() => sql.Write(db =>
    {
        if (sql.IsPostgres) db.Scalar("SELECT pg_advisory_xact_lock(434582148304)");
        return db.Execute("""
            CREATE TABLE IF NOT EXISTS desk_payroll_updates (
                tenant TEXT NOT NULL, id TEXT NOT NULL, status TEXT NOT NULL, message TEXT NOT NULL,
                drafted_by TEXT NOT NULL, drafted_at BIGINT NOT NULL,
                version INTEGER, published_by TEXT, published_at BIGINT,
                PRIMARY KEY (tenant,id), UNIQUE (tenant,version));
            CREATE TABLE IF NOT EXISTS desk_payroll_lookups (
                tenant TEXT NOT NULL, actor_id TEXT NOT NULL, id TEXT NOT NULL, checked_at BIGINT NOT NULL,
                status TEXT NOT NULL, message TEXT NOT NULL, version INTEGER,
                PRIMARY KEY (tenant,actor_id,id));
            """);
    });

    internal DemoReply Updates(DemoActor actor)
    {
        if (!DeskAccess.CanHandle(actor, DeskAccess.PayrollSupport)) return Denied();
        return sql.Read(db => DemoReply.Ok(db.Query(UpdateColumns + """
             WHERE tenant=$p0 ORDER BY drafted_at DESC,id
            """, ReadUpdate, actor.Tenant)));
    }

    internal DemoReply Draft(DemoActor actor, DraftPayrollUpdate command)
    {
        if (!DeskAccess.CanHandle(actor, DeskAccess.PayrollSupport)) return Denied();
        if (!RequestId.IsValid(command.Id) || command.Status is not ("outage" or "restored")
            || string.IsNullOrWhiteSpace(command.Message) || command.Message.Length > 500)
            return DemoReply.Reject(400, "Choose outage or restored and enter a public update of up to 500 characters.");

        return sql.Write(db =>
        {
            var message = command.Message.Trim();
            if (Find(db, actor.Tenant, command.Id) is { } prior)
                return prior.Drafter == actor.UserId && prior.Status == command.Status && prior.Message == message
                    ? DemoReply.Ok(prior) : Conflict();
            var update = new PayrollUpdate(command.Id, command.Status, message, actor.UserId!, Now(), null, null, null);
            db.Execute("""
                INSERT INTO desk_payroll_updates (tenant,id,status,message,drafted_by,drafted_at)
                VALUES ($p0,$p1,$p2,$p3,$p4,$p5)
                """, actor.Tenant, update.Id, update.Status, update.Message, update.Drafter, update.DraftedAt);
            return DemoReply.Created(update);
        });
    }

    internal DemoReply Publish(DemoActor actor, PublishPayrollUpdate command)
    {
        if (!DeskAccess.CanHandle(actor, DeskAccess.PayrollSupport)) return Denied();
        return sql.Write(db =>
        {
            var update = Find(db, actor.Tenant, command.Id);
            if (update is null) return DemoReply.Reject(404, "Payroll update not found.");
            if (update.Version is int publishedVersion)
                return update.Publisher == actor.UserId && command.ExpectedVersion == publishedVersion - 1
                    ? DemoReply.Ok(update) : Conflict();

            var current = Latest(db, actor.Tenant);
            var version = current?.Version ?? 0;
            if (command.ExpectedVersion != version || (current is null && update.Status == "restored")) return Conflict();

            var now = Now();
            db.Execute("""
                UPDATE desk_payroll_updates SET version=$p2,published_by=$p3,published_at=$p4 WHERE tenant=$p0 AND id=$p1
                """, actor.Tenant, update.Id, version + 1, actor.UserId, now);
            return DemoReply.Ok(update with { Version = version + 1, Publisher = actor.UserId, PublishedAt = now });
        });
    }

    internal DemoReply Lookup(DemoActor actor, string id)
    {
        if (!RequestId.IsValid(id)) return DemoReply.Reject(400, "Supply a valid lookup ID.");
        return sql.Write(db =>
        {
            var prior = db.Query("""
                SELECT status,message,version,checked_at FROM desk_payroll_lookups
                WHERE tenant=$p0 AND actor_id=$p1 AND id=$p2
                """, row => new PayrollLookup(id, row.GetString(0), row.GetString(1),
                    row.IsDBNull(2) ? null : row.GetInt32(2), row.GetInt64(3)), actor.Tenant, actor.UserId, id).SingleOrDefault();
            if (prior is not null) return DemoReply.Ok(prior);
            var current = Latest(db, actor.Tenant);
            var lookup = new PayrollLookup(id, current?.Status ?? "unconfirmed", current?.Message ??
                "No confirmed payroll outage has been published. Report a new issue if you are affected.",
                current?.Version, Now());
            db.Execute("INSERT INTO desk_payroll_lookups VALUES ($p0,$p1,$p2,$p3,$p4,$p5,$p6)",
                actor.Tenant, actor.UserId, lookup.Id, lookup.CheckedAt, lookup.Status, lookup.Message, lookup.Version);
            return DemoReply.Created(lookup);
        });
    }

    private long Now() => clock.GetUtcNow().ToUnixTimeSeconds();

    private const string UpdateColumns = """
        SELECT id,status,message,drafted_by,drafted_at,version,published_by,published_at FROM desk_payroll_updates
        """;

    private static PayrollUpdate? Find(Sql.Session db, string tenant, string id) =>
        db.Query(UpdateColumns + " WHERE tenant=$p0 AND id=$p1", ReadUpdate, tenant, id).SingleOrDefault();

    private static PayrollUpdate? Latest(Sql.Session db, string tenant) => db.Query(
        UpdateColumns + " WHERE tenant=$p0 AND version IS NOT NULL ORDER BY version DESC LIMIT 1",
        ReadUpdate, tenant).SingleOrDefault();

    private static PayrollUpdate ReadUpdate(DbDataReader r) =>
        new(r.GetString(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetInt64(4),
            r.IsDBNull(5) ? null : r.GetInt32(5), r.IsDBNull(6) ? null : r.GetString(6),
            r.IsDBNull(7) ? null : r.GetInt64(7));

    private static DemoReply Denied() => DemoReply.Reject(403, "An authorised operator must manage public status updates.");
    private static DemoReply Conflict() => DemoReply.Reject(409, "The status or draft changed. Refresh before publishing.");
}

internal sealed record PayrollUpdate(string Id, string Status, string Message, string Drafter, long DraftedAt,
    int? Version, string? Publisher, long? PublishedAt);
internal sealed record PayrollLookup(string Id, string Status, string Message, int? Version, long CheckedAt);
