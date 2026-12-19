namespace ServiceMind.Demo;

/// <summary>
/// What the onboarding host still keeps itself until Phase 3B gives it modules: the timeline and notification history,
/// and, in the demo profile only, the delivery controls and the local relay's bookkeeping. Requests and Fulfilment keep
/// their own data. In PostgreSQL these tables are in the public schema; each module has its own schema.
/// </summary>
public sealed partial class DemoStore
{
    private readonly Sql sql;

    internal DemoStore(Sql sql) => this.sql = sql;

    private static long Now => DateTimeOffset.UtcNow.ToUnixTimeSeconds();

    internal void Initialise() => sql.Write(session =>
    {
        if (sql.IsPostgres) session.Scalar("SELECT pg_advisory_xact_lock(434582148301)");
        session.Execute(TimelineSchema);
        session.Execute(NotificationSchema);
        return sql.IsPostgres ? 0 : session.Execute(DemoSchema);
    });

    // The demo profile's controls, the local relay's record of what it copied out of each module outbox, and the
    // deliveries it owes each recipient. Production relays with Sinew and has no controls.
    private const string DemoSchema = """
        CREATE TABLE IF NOT EXISTS controls (
            id INTEGER PRIMARY KEY CHECK (id=1), pause_relay INTEGER NOT NULL,
            pause_timeline INTEGER NOT NULL, pause_provider INTEGER NOT NULL, lose_next INTEGER NOT NULL);
        INSERT INTO controls VALUES (1,0,0,0,0) ON CONFLICT(id) DO NOTHING;
        CREATE TABLE IF NOT EXISTS relay_messages (
            source TEXT NOT NULL, sequence INTEGER NOT NULL, message_id TEXT NOT NULL, tenant TEXT NOT NULL,
            request_id TEXT NOT NULL, message_type TEXT NOT NULL, payload BLOB NOT NULL, relayed INTEGER NOT NULL,
            PRIMARY KEY (source,sequence));
        CREATE TABLE IF NOT EXISTS relay_deliveries (
            delivery INTEGER PRIMARY KEY AUTOINCREMENT, source TEXT NOT NULL, sequence INTEGER NOT NULL,
            recipient TEXT NOT NULL, attempts INTEGER NOT NULL DEFAULT 0, due INTEGER NOT NULL DEFAULT 0,
            completed INTEGER, UNIQUE (source,sequence,recipient),
            FOREIGN KEY (source,sequence) REFERENCES relay_messages(source,sequence));
        CREATE INDEX IF NOT EXISTS relay_deliveries_waiting ON relay_deliveries(completed,delivery);
        """;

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

    /// <summary>Consumes the lose-next-reply control. When it asked for it, the provider is paused in the same change.</summary>
    internal bool TakeLostReply() => sql.Write(session =>
        session.Execute("""
            UPDATE controls SET pause_provider=CASE WHEN lose_next=2 THEN 1 ELSE pause_provider END,
                lose_next=0 WHERE lose_next<>0
            """) == 1);
}
