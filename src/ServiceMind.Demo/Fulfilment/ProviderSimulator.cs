namespace ServiceMind.Demo;

public sealed class ProviderSimulator(string file) : IResourceProvider
{
    private readonly Sql sql = new(file);

    Task<ProviderResult?> IResourceProvider.Find(TaskWork work, CancellationToken ct) =>
        Task.FromResult(Find(work.Task.Operation));

    Task<ProviderResult> IResourceProvider.Apply(TaskWork work, CancellationToken ct) =>
        Task.FromResult(Apply(work));

    Task IResourceProvider.Release(TaskWork work, CancellationToken ct)
    {
        Release(work);
        return Task.CompletedTask;
    }

    internal void Initialise() => sql.Write(session => session.Execute("""
        CREATE TABLE IF NOT EXISTS effects (
            operation TEXT PRIMARY KEY NOT NULL, tenant TEXT NOT NULL, plan TEXT NOT NULL, kind TEXT NOT NULL,
            reference TEXT NOT NULL, attributable INTEGER NOT NULL, released INTEGER NOT NULL,
            release_key TEXT UNIQUE);
        """));

    internal ProviderResult? Find(string operation) => sql.Read(session => Find(session, operation));

    internal ProviderResult Apply(TaskWork work) => sql.Write(session =>
    {
        var prior = Find(session, work.Task.Operation);
        if (prior is not null) return prior;

        var existing = (work.Plan.Owner, work.Task.Kind, work.Plan.ReuseDatabase) switch
        {
            ("maya", "repository", _) => "inventory-contributor-maya",
            ("maya", "database", true) => "inventory-development-db-R42",
            _ => null
        };
        var attributable = existing is null && work.Task.Kind != "training";
        var reference = existing ?? $"{work.Task.Kind}-{Guid.NewGuid():N}";
        session.Execute("INSERT INTO effects VALUES ($p0,$p1,$p2,$p3,$p4,$p5,0,NULL)",
            work.Task.Operation, work.Plan.Tenant, work.Plan.Id, work.Task.Kind, reference, attributable);
        return new ProviderResult(work.Task.Operation, reference, attributable, Released: false);
    });

    internal void Release(TaskWork work) => sql.Write(session =>
    {
        var changed = session.Execute("""
            UPDATE effects SET released=1,release_key=$p2
            WHERE operation=$p0 AND reference=$p1 AND attributable=1
            AND (released=0 OR release_key=$p2)
            """, work.Task.Operation, work.Task.Reference, DemoStore.ReleaseKey(work.Task.Operation));
        if (changed != 1)
            throw new InvalidDataException("Release must match the original provider operation and exact resource.");
        return changed;
    });

    internal object List(string tenant, string plan) => sql.Read(session => session.Query("""
        SELECT operation,kind,reference,attributable,released,release_key
        FROM effects WHERE tenant=$p0 AND plan=$p1 ORDER BY rowid
        """, row => new
    {
        operation = row.GetString(0), kind = row.GetString(1), reference = row.GetString(2),
        attributable = row.GetBoolean(3), released = row.GetBoolean(4),
        releaseKey = row.IsDBNull(5) ? null : row.GetString(5)
    }, tenant, plan));

    private static ProviderResult? Find(Sql.Session session, string operation) => session.Query("""
        SELECT reference,attributable,released FROM effects WHERE operation=$p0
        """, row => new ProviderResult(operation, row.GetString(0), row.GetBoolean(1), row.GetBoolean(2)),
        operation).SingleOrDefault();
}
