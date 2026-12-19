using System.Data.Common;
using static ServiceMind.ServiceDesk.Operations.OperationsData;

namespace ServiceMind.ServiceDesk.Operations;

public sealed class CmdbStore
{
    private readonly Sql sql;
    private readonly TimeProvider clock;
    internal CmdbStore(Sql sql, TimeProvider clock) => (this.sql, this.clock) = (sql, clock);

    internal DemoReply Read(DemoActor actor, string? service, string? id)
    {
        if (!Any(actor)) return Denied();
        if (id is null)
        {
            if (service == "enterprise")
                return EnterpriseAccess(actor) ? sql.Read(db => DemoReply.Ok(EnterpriseGraph(db,actor.Tenant))) : Denied();
            if (!IsService(service)) return Invalid("Choose VPN or payroll.");
            return CanAccess(actor, service!) ? sql.Read(db => DemoReply.Ok(Graph(db, actor.Tenant, service!))) : Denied();
        }
        return sql.Read(db => Load(db, actor.Tenant, id) is { } item && CanAccess(actor, item.Service)
            ? DemoReply.Ok(new { item, impact = VisibleImpact(actor,Assess(AssessmentGraph(db, actor.Tenant, item.Service), id)), activity = Activity(db, actor, "ci", id) })
            : Hidden());
    }

    internal DemoReply Create(DemoActor actor, CreateCi command)
    {
        if (!Any(actor)) return Denied();
        if (!RequestId.IsValid(command.Id) || !IsService(command.Service) || !Text(command.Name, 120) ||
            command.Kind is not ("service" or "application" or "infrastructure") || !ValidCriticality(command.Criticality))
            return Invalid("Supply a valid ID, service, name, type and criticality.");
        if (!CanAccess(actor, command.Service!)) return Denied();
        return sql.Write(db =>
        {
            var item = new ConfigurationItem(command.Id, command.Service!, command.Name!.Trim(), command.Kind!,
                command.Criticality!, "active", 1, actor.UserId!);
            if (Load(db, actor.Tenant, item.Id) is { } prior)
                return !CanAccess(actor, prior.Service) ? Hidden() : prior == item ? DemoReply.Ok(prior) : Conflict();
            if (Convert.ToInt32(db.Scalar("SELECT COUNT(*) FROM ops_ci WHERE tenant=$p0 AND service=$p1", actor.Tenant, item.Service)) >= 500)
                return Conflict();
            db.Execute("INSERT INTO ops_ci VALUES ($p0,$p1,$p2,$p3,$p4,$p5,$p6,$p7,$p8)", actor.Tenant,
                item.Id,item.Service,item.Name,item.Kind,item.Criticality,item.State,item.Revision,item.Owner);
            Audit(db, actor, "ci", item.Id, 1, "registered", item.Name, Now());
            return DemoReply.Created(item);
        });
    }

    internal DemoReply Update(DemoActor actor, UpdateCi command) => sql.Write(db =>
    {
        if (!Any(actor)) return Denied();
        var item = Load(db, actor.Tenant, command.Id);
        if (item is null || !CanAccess(actor, item.Service)) return Hidden();
        if (item.Revision != command.ExpectedRevision) return Conflict();
        if (!Text(command.Name, 120) || !ValidCriticality(command.Criticality) || command.State is not ("active" or "maintenance" or "retired"))
            return Invalid("Supply a name, criticality and lifecycle state.");
        if (item.State == "retired") return Conflict();
        if (command.State == "retired" && Convert.ToInt32(db.Scalar("""
            SELECT COUNT(*) FROM ops_dependencies WHERE tenant=$p0 AND (dependent_id=$p1 OR dependency_id=$p1)
            """, actor.Tenant, item.Id)) != 0) return Conflict();
        var next = item with { Name = command.Name!.Trim(), Criticality = command.Criticality!, State = command.State!, Revision = item.Revision + 1 };
        db.Execute("UPDATE ops_ci SET name=$p2,criticality=$p3,state=$p4,revision=$p5 WHERE tenant=$p0 AND id=$p1",
            actor.Tenant, next.Id,next.Name,next.Criticality,next.State,next.Revision);
        Audit(db, actor, "ci", next.Id, next.Revision, "updated", $"{next.Name}; {next.Criticality}; {next.State}", Now());
        return DemoReply.Ok(next);
    });

    internal DemoReply Dependency(DemoActor actor, UpdateDependency command) => sql.Write(db =>
    {
        if (!Any(actor)) return Denied();
        var item = Load(db, actor.Tenant, command.Id);
        var dependency = Load(db, actor.Tenant, command.DependencyId);
        if (item is null || dependency is null || !CanAccess(actor, item.Service) || !CanAccess(actor,dependency.Service)) return Hidden();
        var crossService = item.Service != dependency.Service;
        if (crossService && !EnterpriseAccess(actor)) return Denied();
        if (item.Revision != command.ExpectedRevision || (crossService && dependency.Revision != command.ExpectedDependencyRevision) ||
            item.Id == dependency.Id || item.State == "retired" || dependency.State == "retired") return Conflict();
        var graph = EnterpriseGraph(db, actor.Tenant);
        var exists = graph.Dependencies.Any(e => e.DependentId == item.Id && e.DependencyId == dependency.Id);
        if (command.Add == exists) return Conflict();
        if (command.Add)
        {
            if (Affected(graph, item.Id).Contains(dependency.Id) || graph.Dependencies.Count(e => e.DependentId == item.Id) >= 20) return Conflict();
            db.Execute("INSERT INTO ops_dependencies VALUES ($p0,$p1,$p2)", actor.Tenant,item.Id,dependency.Id);
        }
        else db.Execute("DELETE FROM ops_dependencies WHERE tenant=$p0 AND dependent_id=$p1 AND dependency_id=$p2", actor.Tenant,item.Id,dependency.Id);
        db.Execute("UPDATE ops_ci SET revision=$p2 WHERE tenant=$p0 AND id=$p1", actor.Tenant,item.Id,item.Revision+1);
        var now = Now();
        Audit(db, actor,"ci",item.Id,item.Revision+1,command.Add ? "dependency-added" : "dependency-removed",
            crossService ? "Cross-service dependency changed by an inventory manager." : dependency.Id,now);
        if (crossService)
            db.Execute("INSERT INTO inventory_dependency_history VALUES ($p0,$p1,$p2,$p3,$p4,$p5,$p6)",actor.Tenant,item.Id,item.Revision+1,dependency.Id,command.Add?"added":"removed",actor.UserId,now);
        return DemoReply.Ok(item with { Revision = item.Revision + 1 });
    });

    private long Now() => clock.GetUtcNow().ToUnixTimeSeconds();
    internal static bool ValidCriticality(string? value) => value is "low" or "medium" or "high" or "critical";
    private const string Columns = "SELECT id,service,name,kind,criticality,state,revision,owner_id FROM ops_ci";
    private static ConfigurationItem Row(DbDataReader r) => new(r.GetString(0),r.GetString(1),r.GetString(2),r.GetString(3),r.GetString(4),r.GetString(5),r.GetInt32(6),r.GetString(7));
    internal static ConfigurationItem? Load(Sql.Session db,string tenant,string? id) => db.Query(Columns + " WHERE tenant=$p0 AND id=$p1", Row,tenant,id).SingleOrDefault();
    internal static ConfigurationGraph Graph(Sql.Session db,string tenant,string service) => new(
        db.Query(Columns + " WHERE tenant=$p0 AND service=$p1 ORDER BY id", Row,tenant,service),
        db.Query("""
            SELECT d.dependent_id,d.dependency_id FROM ops_dependencies d JOIN ops_ci c
            ON c.tenant=d.tenant AND c.id=d.dependent_id JOIN ops_ci target
            ON target.tenant=d.tenant AND target.id=d.dependency_id
            WHERE d.tenant=$p0 AND c.service=$p1 AND target.service=$p1 ORDER BY d.dependent_id,d.dependency_id
            """, r => new ConfigurationDependency(r.GetString(0),r.GetString(1)),tenant,service));

    internal static bool EnterpriseAccess(DemoActor actor) => actor.IsInventoryManager && CanAccess(actor,"vpn") && CanAccess(actor,"payroll");

    internal static ConfigurationGraph EnterpriseGraph(Sql.Session db,string tenant) => new(
        db.Query(Columns+" WHERE tenant=$p0 ORDER BY id",Row,tenant),
        db.Query("SELECT dependent_id,dependency_id FROM ops_dependencies WHERE tenant=$p0 ORDER BY dependent_id,dependency_id",
            r=>new ConfigurationDependency(r.GetString(0),r.GetString(1)),tenant));

    internal static bool HasCrossServiceDependencies(Sql.Session db,string tenant) => db.Scalar("""
        SELECT 1 FROM ops_dependencies d JOIN ops_ci a ON a.tenant=d.tenant AND a.id=d.dependent_id
        JOIN ops_ci b ON b.tenant=d.tenant AND b.id=d.dependency_id WHERE d.tenant=$p0 AND a.service<>b.service LIMIT 1
        """,tenant) is not null;

    internal static ConfigurationGraph AssessmentGraph(Sql.Session db,string tenant,string service) =>
        HasCrossServiceDependencies(db,tenant) ? EnterpriseGraph(db,tenant) : Graph(db,tenant,service);

    internal static bool CanCoordinate(DemoActor actor,ChangeImpact impact) => !impact.CrossService || EnterpriseAccess(actor);

    internal static ChangeImpact VisibleImpact(DemoActor actor,ChangeImpact impact)
    {
        var permitted=impact.Affected.Where(ci=>CanAccess(actor,ci.Service)).ToArray();
        return impact with {Affected=permitted,RestrictedCount=impact.Affected.Length-permitted.Length};
    }

    private static HashSet<string> Affected(ConfigurationGraph graph, string id)
    {
        var reverse = graph.Dependencies.ToLookup(e => e.DependencyId, e => e.DependentId);
        var visited = new HashSet<string>(StringComparer.Ordinal) { id };
        var pending = new Queue<string>();
        pending.Enqueue(id);
        while (pending.TryDequeue(out var current))
            foreach (var dependent in reverse[current])
                if (visited.Add(dependent)) pending.Enqueue(dependent);
        return visited;
    }

    internal static ChangeImpact Assess(ConfigurationGraph graph, string id)
    {
        var ids = Affected(graph,id);
        var affected = graph.Items.Where(item => ids.Contains(item.Id)).ToArray();
        var crossService=affected.Select(item=>item.Service).Distinct().Count()>1;
        var risk = crossService || affected.Any(item => item.Criticality == "critical") || affected.Length >= 5 ? "high"
            : affected.Any(item => item.Criticality is "high" or "medium") || affected.Length > 1 ? "medium" : "low";
        return new(risk, affected, Fingerprint(graph), "Dependency traversal and recorded criticality; verify inventory and rollback before approval.",crossService);
    }
}

internal sealed record ConfigurationItem(string Id,string Service,string Name,string Kind,string Criticality,string State,int Revision,string Owner);
internal sealed record ConfigurationDependency(string DependentId,string DependencyId);
internal sealed record ConfigurationGraph(List<ConfigurationItem> Items,List<ConfigurationDependency> Dependencies);
internal sealed record ChangeImpact(string Risk,ConfigurationItem[] Affected,string Fingerprint,string Explanation,bool CrossService=false,int RestrictedCount=0);
