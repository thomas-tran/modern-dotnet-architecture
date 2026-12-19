using System.Data.Common;

namespace ServiceMind.ServiceDesk.Equipment;

public sealed class EquipmentStore
{
    private readonly Sql sql;

    internal EquipmentStore(Sql sql) => this.sql = sql;

    internal void Initialise() => sql.Write(session =>
    {
        if (sql.IsPostgres) session.Scalar("SELECT pg_advisory_xact_lock(434582148302)");
        return session.Execute("""
            CREATE TABLE IF NOT EXISTS equipment_requests (
                tenant TEXT NOT NULL, id TEXT NOT NULL, owner_id TEXT NOT NULL, reviewer_id TEXT NOT NULL,
                revision INTEGER NOT NULL, created_at BIGINT NOT NULL, PRIMARY KEY (tenant,id));
            CREATE TABLE IF NOT EXISTS equipment_terms (
                tenant TEXT NOT NULL, request_id TEXT NOT NULL, revision INTEGER NOT NULL,
                item TEXT NOT NULL, catalogue_version INTEGER NOT NULL, model TEXT NOT NULL, model_name TEXT NOT NULL,
                PRIMARY KEY (tenant,request_id,revision),
                FOREIGN KEY (tenant,request_id) REFERENCES equipment_requests(tenant,id));
            CREATE TABLE IF NOT EXISTS equipment_decisions (
                tenant TEXT NOT NULL, request_id TEXT NOT NULL, revision INTEGER NOT NULL, id TEXT NOT NULL,
                reviewer_id TEXT NOT NULL, outcome TEXT NOT NULL CHECK (outcome IN ('approved','declined')),
                retry_key TEXT NOT NULL, decided_at BIGINT NOT NULL,
                PRIMARY KEY (tenant,request_id), UNIQUE (tenant,request_id,revision),
                FOREIGN KEY (tenant,request_id,revision) REFERENCES equipment_terms(tenant,request_id,revision));
            CREATE TABLE IF NOT EXISTS equipment_dispatch (
                tenant TEXT NOT NULL, request_id TEXT NOT NULL, revision INTEGER NOT NULL,
                id TEXT NOT NULL UNIQUE, operator_id TEXT, reference TEXT, dispatched_at BIGINT, received_at BIGINT,
                PRIMARY KEY (tenant,request_id),
                FOREIGN KEY (tenant,request_id,revision) REFERENCES equipment_decisions(tenant,request_id,revision));
            """);
    });

    private const string ReadSql = """
        SELECT r.id,r.owner_id,r.reviewer_id,r.revision,r.created_at,
            t.item,t.catalogue_version,t.model,t.model_name,d.id,d.outcome,d.decided_at,d.retry_key,
            f.id,f.operator_id,f.reference,f.dispatched_at,f.received_at
        FROM equipment_requests r
        JOIN equipment_terms t ON t.tenant=r.tenant AND t.request_id=r.id AND t.revision=r.revision
        LEFT JOIN equipment_decisions d ON d.tenant=r.tenant AND d.request_id=r.id
        LEFT JOIN equipment_dispatch f ON f.tenant=r.tenant AND f.request_id=r.id
        """;

    internal DemoReply List(DemoActor actor) => sql.Read(session => DemoReply.Ok(session.Query(
        ReadSql + """
         WHERE r.tenant=$p0 AND (r.owner_id=$p1 OR ($p2=1 AND r.reviewer_id=$p1) OR $p3=1)
         ORDER BY r.created_at DESC,r.id
        """, ReadRow, actor.Tenant, actor.UserId, actor.IsReviewer, actor.IsOperator).Select(row => row.View)));

    internal DemoReply Read(DemoActor actor, string id) => sql.Read(session =>
    {
        var row = Load(session, actor.Tenant, id);
        return row is not null && (row.View.Owner == actor.UserId || actor.IsOperator
            || (actor.IsReviewer && row.View.Reviewer == actor.UserId))
            ? DemoReply.Ok(row.View) : Hidden();
    });

    internal DemoReply Submit(DemoActor actor, SubmitHeadset command)
    {
        if (!actor.IsEmployee) return DemoReply.Reject(403, "Sign in as an employee to request a headset.");
        if (!RequestId.IsValid(command.Id))
            return DemoReply.Reject(400, "Enter a request ID with up to 64 letters, digits or hyphens.");
        var model = HeadsetCatalogue.Find(command.Model);
        if (model is null) return BadModel();
        var reviewer = actor.ReviewerId ?? "priya";
        if (actor.UserId == reviewer) return DemoReply.Reject(403, "The requester needs a separate reviewer.");

        return sql.Write(session =>
        {
            var existing = Load(session, actor.Tenant, command.Id);
            if (existing is not null)
            {
                if (existing.View.Owner != actor.UserId) return Hidden();
                var original = session.Scalar("""
                    SELECT model FROM equipment_terms WHERE tenant=$p0 AND request_id=$p1 AND revision=1
                    """, actor.Tenant, command.Id);
                return Equals(original, model.Code) ? DemoReply.Ok(existing.View)
                    : DemoReply.Reject(409, "That request ID already has different original terms.");
            }

            session.Execute("INSERT INTO equipment_requests VALUES ($p0,$p1,$p2,$p3,1,$p4)",
                actor.Tenant, command.Id, actor.UserId, reviewer, Now());
            SaveTerms(session, actor.Tenant, command.Id, 1, model);
            return DemoReply.Created(Load(session, actor.Tenant, command.Id)!.View);
        });
    }

    internal DemoReply Revise(DemoActor actor, ReviseHeadset command)
    {
        var model = HeadsetCatalogue.Find(command.Model);
        if (model is null) return BadModel();

        return sql.Write(session =>
        {
            var row = LoadOwned(session, actor, command.Id);
            if (row is null) return Hidden();
            var request = row.View;
            if (request.Revision != command.ExpectedRevision || request.Decision is not null) return Conflict();
            if (request.Model == model.Code && request.CatalogueVersion == HeadsetCatalogue.Version)
                return DemoReply.Ok(request);

            var revision = request.Revision + 1;
            SaveTerms(session, actor.Tenant, command.Id, revision, model);
            session.Execute("UPDATE equipment_requests SET revision=$p2 WHERE tenant=$p0 AND id=$p1",
                actor.Tenant, command.Id, revision);
            return DemoReply.Ok(Load(session, actor.Tenant, command.Id)!.View);
        });
    }

    internal DemoReply Decide(DemoActor actor, DecideHeadset command)
    {
        if (!actor.IsReviewer) return DemoReply.Reject(403, "A human reviewer must decide this request.");
        if (command.Outcome is not ("approved" or "declined"))
            return DemoReply.Reject(400, "Choose approved or declined.");
        if (command.RetryKey.Length is < 1 or > 96)
            return DemoReply.Reject(400, "Send an Idempotency-Key of at most 96 characters.");

        return sql.Write(session =>
        {
            var row = Load(session, actor.Tenant, command.Id);
            if (row is null || row.View.Reviewer != actor.UserId) return Hidden();
            var request = row.View;
            if (request.Owner == actor.UserId) return DemoReply.Reject(403, "Requesters cannot review their own orders.");
            if (request.Revision != command.ExpectedRevision) return Conflict();
            if (request.Decision is { } previous)
                return row.RetryKey == command.RetryKey && previous.Outcome == command.Outcome
                    ? DemoReply.Ok(previous) : Conflict();

            var decision = new EquipmentDecision(Guid.NewGuid().ToString("N"), request.Revision,
                request.Reviewer, command.Outcome, Now());
            session.Execute("INSERT INTO equipment_decisions VALUES ($p0,$p1,$p2,$p3,$p4,$p5,$p6,$p7)",
                actor.Tenant, command.Id, decision.Revision, decision.Id, decision.Reviewer, decision.Outcome,
                command.RetryKey, decision.DecidedAt);
            if (decision.Outcome == "approved")
                session.Execute("""
                    INSERT INTO equipment_dispatch (tenant,request_id,revision,id) VALUES ($p0,$p1,$p2,$p3)
                    """, actor.Tenant, command.Id, decision.Revision, Guid.NewGuid().ToString("N"));
            return DemoReply.Ok(decision);
        });
    }

    internal DemoReply RecordDispatch(DemoActor actor, DispatchHeadset command)
    {
        if (!actor.IsOperator) return DemoReply.Reject(403, "An operator must record dispatch.");
        var reference = command.Reference?.Trim();
        if (string.IsNullOrEmpty(reference) || reference.Length > 100)
            return DemoReply.Reject(400, "Enter a dispatch reference of up to 100 characters.");
        return sql.Write(session =>
        {
            var row = Load(session, actor.Tenant, command.Id);
            if (row is null) return Hidden();
            var request = row.View;
            if (request.Revision != command.ExpectedRevision || request.Dispatch is not { } task) return Conflict();
            if (task.DispatchedAt is not null)
                return task.Reference == reference ? DemoReply.Ok(request) : Conflict();

            session.Execute("""
                UPDATE equipment_dispatch SET operator_id=$p2, reference=$p3, dispatched_at=$p4
                WHERE tenant=$p0 AND request_id=$p1
                """, actor.Tenant, command.Id, actor.UserId, reference, Now());
            return DemoReply.Ok(Load(session, actor.Tenant, command.Id)!.View);
        });
    }

    internal DemoReply ConfirmReceipt(DemoActor actor, ReceiveHeadset command) => sql.Write(session =>
    {
        var row = LoadOwned(session, actor, command.Id);
        if (row is null) return Hidden();
        var request = row.View;
        if (request.Revision != command.ExpectedRevision || request.Dispatch?.DispatchedAt is null) return Conflict();
        if (request.Dispatch.ReceivedAt is not null) return DemoReply.Ok(request);
        session.Execute("UPDATE equipment_dispatch SET received_at=$p2 WHERE tenant=$p0 AND request_id=$p1",
            actor.Tenant, command.Id, Now());
        return DemoReply.Ok(Load(session, actor.Tenant, command.Id)!.View);
    });

    private static long Now() => DateTimeOffset.UtcNow.ToUnixTimeSeconds();

    private static void SaveTerms(Sql.Session session, string tenant, string id, int revision, HeadsetModel model) =>
        session.Execute("INSERT INTO equipment_terms VALUES ($p0,$p1,$p2,$p3,$p4,$p5,$p6)",
            tenant, id, revision, HeadsetCatalogue.Item, HeadsetCatalogue.Version, model.Code, model.Name);

    private static EquipmentRow? Load(Sql.Session session, string tenant, string id) =>
        session.Query(ReadSql + " WHERE r.tenant=$p0 AND r.id=$p1", ReadRow, tenant, id).SingleOrDefault();

    private static EquipmentRow? LoadOwned(Sql.Session session, DemoActor actor, string id) =>
        actor.IsEmployee && Load(session, actor.Tenant, id) is { } row && row.View.Owner == actor.UserId ? row : null;

    private static EquipmentRow ReadRow(DbDataReader r)
    {
        var reviewer = r.GetString(2);
        var revision = r.GetInt32(3);
        var decision = r.IsDBNull(9) ? null : new EquipmentDecision(r.GetString(9), revision, reviewer,
            r.GetString(10), r.GetInt64(11));
        var dispatch = r.IsDBNull(13) ? null : new EquipmentDispatch(r.GetString(13), Text(14), Text(15),
            Time(16), Time(17));

        return new(new(r.GetString(0), r.GetString(1), reviewer, revision, r.GetInt64(4),
            r.GetString(5), r.GetInt32(6), r.GetString(7), r.GetString(8), decision, dispatch), Text(12));

        string? Text(int index) => r.IsDBNull(index) ? null : r.GetString(index);
        long? Time(int index) => r.IsDBNull(index) ? null : r.GetInt64(index);
    }

    private static DemoReply BadModel() => DemoReply.Reject(400, "Choose an available headset model.");
    private static DemoReply Hidden() => DemoReply.Reject(404, "Equipment request not found.");
    private static DemoReply Conflict() => DemoReply.Reject(409, "The revision or request state changed. Refresh the request.");

    private sealed record EquipmentRow(EquipmentRequest View, string? RetryKey);
}

internal sealed record EquipmentRequest(string Id, string Owner, string Reviewer, int Revision, long CreatedAt,
    string Item, int CatalogueVersion, string Model, string ModelName, EquipmentDecision? Decision, EquipmentDispatch? Dispatch)
{
    public string State => (Decision?.Outcome, Dispatch?.DispatchedAt, Dispatch?.ReceivedAt) switch
    {
        (null, _, _) => "pending-review",
        ("declined", _, _) => "declined",
        (_, null, _) => "pending-dispatch",
        (_, _, null) => "dispatched",
        _ => "received"
    };
}

internal sealed record EquipmentDecision(string Id, int Revision, string Reviewer, string Outcome, long DecidedAt);
internal sealed record EquipmentDispatch(string Id, string? Operator, string? Reference, long? DispatchedAt, long? ReceivedAt);
