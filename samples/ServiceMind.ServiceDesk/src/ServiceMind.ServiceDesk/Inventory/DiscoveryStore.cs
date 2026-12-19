using System.Data.Common;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using ServiceMind.ServiceDesk.Operations;
using Sinew;
using static ServiceMind.ServiceDesk.Operations.OperationsData;

namespace ServiceMind.ServiceDesk.Inventory;

internal sealed record Observation(string Id,string ConnectorId,string Service,string ExternalId,string Name,string Kind,string Criticality,
    int Revision,string State,string? CiId,int? ReviewedRevision,string? ReviewerId,string? ReviewNote,long LastSeen);
internal sealed record BatchReceipt(string BatchId,long Sequence,int ItemCount,long ReceivedAt);

public sealed class DiscoveryStore
{
    private readonly Sql sql;
    private readonly TimeProvider clock;
    internal DiscoveryStore(Sql sql,TimeProvider clock)=>(this.sql,this.clock)=(sql,clock);
    private long Now()=>clock.GetUtcNow().ToUnixTimeSeconds();
    private const string Columns="id,connector_id,service,external_id,name,kind,criticality,revision,state,ci_id,reviewed_revision,reviewer_id,review_note,last_seen";
    private static Observation Row(DbDataReader r)=>new(r.GetString(0),r.GetString(1),r.GetString(2),r.GetString(3),r.GetString(4),r.GetString(5),r.GetString(6),r.GetInt32(7),r.GetString(8),
        NullableString(r,9),r.IsDBNull(10)?null:r.GetInt32(10),NullableString(r,11),NullableString(r,12),r.GetInt64(13));
    private static Observation? Load(Sql.Session db,string tenant,string id)=>db.Query("SELECT "+Columns+" FROM discovery_observations WHERE tenant=$p0 AND id=$p1",Row,tenant,id).SingleOrDefault();
    private static bool Collector(DemoActor actor,string service)=>actor.Kind==CallerKind.Workload&&actor.ServiceId=="discovery"&&
        actor.Roles?.Contains(service=="vpn"?"ServiceMind.Discovery.Vpn":"ServiceMind.Discovery.Payroll")==true;
    private static bool ValidExternal(string? id)=>Text(id,512)&&id!.All(c=>char.IsAsciiLetterOrDigit(c)||c is '/' or '-' or '_' or '.' or ':');
    private static bool ValidItem(DiscoveredItem? item)=>item is not null&&ValidExternal(item.ExternalId)&&Text(item.Name,120)&&
        item.Kind is "service" or "application" or "infrastructure"&&CmdbStore.ValidCriticality(item.Criticality);
    private static string Identity(string external)=>Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(external))).ToLowerInvariant();

    internal DemoReply Ingest(DemoActor actor,ObserveInventory command)
    {
        if(!IsService(command.Service)||!Collector(actor,command.Service!))return Denied();
        if(!RequestId.IsValid(command.BatchId)||command.Sequence is <1 or >9_007_199_254_740_991||command.Items is not {Length:>=1 and <=50}||!command.Items.All(ValidItem))
            return Invalid("Supply a batch identifier, increasing sequence and 1 to 50 bounded inventory observations.");
        var items=command.Items.Select(i=>new DiscoveredItem(i.ExternalId!.ToLowerInvariant(),i.Name!.Trim(),i.Kind,i.Criticality))
            .OrderBy(i=>i.ExternalId,StringComparer.Ordinal).ToArray();
        if(items.Select(i=>i.ExternalId).Distinct(StringComparer.Ordinal).Count()!=items.Length)return Invalid("External resource identifiers must be unique within a batch.");
        var fingerprint=Fingerprint(new{command.Sequence,items});
        var connector=actor.UserId!;
        return sql.Write(db=>
        {
            var prior=db.Query("SELECT sequence,fingerprint,item_count,received_at FROM discovery_batches WHERE tenant=$p0 AND connector_id=$p1 AND service=$p2 AND batch_id=$p3",
                r=>new {Sequence=r.GetInt64(0),Fingerprint=r.GetString(1),Count=r.GetInt32(2),ReceivedAt=r.GetInt64(3)},actor.Tenant,connector,command.Service,command.BatchId).SingleOrDefault();
            if(prior is not null)return prior.Fingerprint==fingerprint?DemoReply.Ok(new BatchReceipt(command.BatchId!,prior.Sequence,prior.Count,prior.ReceivedAt)):Conflict();
            var now=Now();
            if(Convert.ToInt32(db.Scalar("SELECT COUNT(*) FROM discovery_batches WHERE tenant=$p0 AND service=$p1 AND received_at>=$p2",actor.Tenant,command.Service,now-60))>=120)
                return DemoReply.Reject(429,"Discovery rate limit reached for this service. Retry the same batch after the collection interval.");
            var last=Convert.ToInt64(db.Scalar("SELECT last_sequence FROM discovery_cursors WHERE tenant=$p0 AND connector_id=$p1 AND service=$p2",actor.Tenant,connector,command.Service)??0L);
            if(command.Sequence<=last)return Conflict();
            var rows=items.Select(item=>(Item:item,Id:Identity(item.ExternalId!),Previous:Load(db,actor.Tenant,Identity(item.ExternalId!)))).ToArray();
            if(rows.Any(r=>r.Previous is { } previous&&(previous.ConnectorId!=connector||previous.Service!=command.Service||previous.ExternalId!=r.Item.ExternalId)))
                return Conflict();
            var count=Convert.ToInt32(db.Scalar("SELECT COUNT(*) FROM discovery_observations WHERE tenant=$p0 AND service=$p1",actor.Tenant,command.Service));
            if(count+rows.Count(r=>r.Previous is null)>1000)return DemoReply.Reject(409,"The service discovery inventory has reached its configured pilot capacity.");
            foreach(var row in rows)
            {
                var item=row.Item;
                if(row.Previous is null)
                {
                    db.Execute("INSERT INTO discovery_observations (tenant,"+Columns+") VALUES ($p0,$p1,$p2,$p3,$p4,$p5,$p6,$p7,1,'pending-review',NULL,NULL,NULL,NULL,$p8)",
                        actor.Tenant,row.Id,connector,command.Service,item.ExternalId,item.Name,item.Kind,item.Criticality,now);
                    continue;
                }
                var previous=row.Previous;
                if(previous.Name==item.Name&&previous.Kind==item.Kind&&previous.Criticality==item.Criticality)
                    db.Execute("UPDATE discovery_observations SET last_seen=$p2 WHERE tenant=$p0 AND id=$p1",actor.Tenant,row.Id,now);
                else db.Execute("""
                    UPDATE discovery_observations SET name=$p2,kind=$p3,criticality=$p4,revision=$p5,state='pending-review',last_seen=$p6
                    WHERE tenant=$p0 AND id=$p1
                    """,actor.Tenant,row.Id,item.Name,item.Kind,item.Criticality,previous.Revision+1,now);
            }
            db.Execute("""
                INSERT INTO discovery_cursors VALUES ($p0,$p1,$p2,$p3)
                ON CONFLICT(tenant,connector_id,service) DO UPDATE SET last_sequence=excluded.last_sequence
                """,actor.Tenant,connector,command.Service,command.Sequence);
            db.Execute("INSERT INTO discovery_batches VALUES ($p0,$p1,$p2,$p3,$p4,$p5,$p6,$p7)",actor.Tenant,connector,command.Service,command.BatchId,command.Sequence,fingerprint,items.Length,now);
            return DemoReply.Created(new BatchReceipt(command.BatchId!,command.Sequence,items.Length,now));
        });
    }

    internal DemoReply Read(DemoActor actor,string? service,string? after,string? id)
    {
        if(!Any(actor))return Denied();
        if(id is not null)return sql.Read(db=>
        {
            var item=Load(db,actor.Tenant,id);
            if(item is null||!CanAccess(actor,item.Service))return Hidden();
            return DemoReply.Ok(new {item,configuration=item.CiId is null?null:CmdbStore.Load(db,actor.Tenant,item.CiId),
                history=db.Query("""
                    SELECT revision,reviewer_id,decision,note,ci_id,ci_revision,reviewed_at,source_snapshot FROM discovery_reviews
                    WHERE tenant=$p0 AND observation_id=$p1 ORDER BY revision DESC LIMIT 100
                    """,r=>new {revision=r.GetInt32(0),reviewer=r.GetString(1),decision=r.GetString(2),note=r.GetString(3),
                    ciId=NullableString(r,4),ciRevision=r.IsDBNull(5)?null:(int?)r.GetInt32(5),reviewedAt=r.GetInt64(6),source=JsonSerializer.Deserialize<DiscoveredItem>(r.GetString(7))},actor.Tenant,id)});
        });
        if(!IsService(service)||!CanAccess(actor,service!))return Denied();
        if(after is not null&&!RequestId.IsValid(after))return Invalid("Provide a valid observation cursor.");
        return sql.Read(db=>
        {
            var rows=db.Query("SELECT "+Columns+" FROM discovery_observations WHERE tenant=$p0 AND service=$p1 AND id>$p2 ORDER BY id LIMIT 101",Row,actor.Tenant,service,after??"");
            return DemoReply.Ok(new {items=rows.Take(100).ToArray(),next=rows.Count>100?rows[99].Id:null});
        });
    }

    internal DemoReply Review(DemoActor actor,ReviewObservation command)
    {
        if(!actor.IsInventoryManager)return Denied();
        if(!Text(command.Note)||command.Decision is not ("accept" or "reject"))return Invalid("Supply a review decision and rationale.");
        return sql.Write(db=>
        {
            var item=Load(db,actor.Tenant,command.Id);
            if(item is null||!CanAccess(actor,item.Service))return Hidden();
            if(item.Revision!=command.ExpectedRevision)return Conflict();
            if(item.State!="pending-review")
            {
                var previous=db.Query("""
                    SELECT reviewer_id,decision,note,expected_ci_revision FROM discovery_reviews
                    WHERE tenant=$p0 AND observation_id=$p1 AND revision=$p2
                    """,r=>new {Reviewer=r.GetString(0),Decision=r.GetString(1),Note=r.GetString(2),ExpectedCi=r.IsDBNull(3)?null:(int?)r.GetInt32(3)},actor.Tenant,item.Id,item.Revision).SingleOrDefault();
                return previous is not null&&previous.Reviewer==actor.UserId&&previous.Decision==command.Decision&&previous.Note==command.Note!.Trim()&&previous.ExpectedCi==command.ExpectedCiRevision
                    ?DemoReply.Ok(new {item,configuration=item.CiId is null?null:CmdbStore.Load(db,actor.Tenant,item.CiId)}):Conflict();
            }
            var now=Now();
            var ci=item.CiId is null?null:CmdbStore.Load(db,actor.Tenant,item.CiId);
            if(command.Decision=="accept")
            {
                if(item.CiId is null)
                {
                    if(command.ExpectedCiRevision is not null)return Conflict();
                    if(Convert.ToInt32(db.Scalar("SELECT COUNT(*) FROM ops_ci WHERE tenant=$p0 AND service=$p1",actor.Tenant,item.Service))>=500)return Conflict();
                    ci=new ConfigurationItem("disc-"+item.Id[..59],item.Service,item.Name,item.Kind,item.Criticality,"active",1,actor.UserId!);
                    if(CmdbStore.Load(db,actor.Tenant,ci.Id) is not null)return Conflict();
                    db.Execute("INSERT INTO ops_ci VALUES ($p0,$p1,$p2,$p3,$p4,$p5,$p6,$p7,$p8)",actor.Tenant,ci.Id,ci.Service,ci.Name,ci.Kind,ci.Criticality,ci.State,ci.Revision,ci.Owner);
                }
                else
                {
                    if(ci is null||ci.Service!=item.Service||ci.State=="retired"||ci.Revision!=command.ExpectedCiRevision||ci.Kind!=item.Kind)return Conflict();
                    ci=ci with {Name=item.Name,Criticality=item.Criticality,Revision=ci.Revision+1};
                    db.Execute("UPDATE ops_ci SET name=$p2,criticality=$p3,revision=$p4 WHERE tenant=$p0 AND id=$p1",actor.Tenant,ci.Id,ci.Name,ci.Criticality,ci.Revision);
                }
                Audit(db,actor,"ci",ci.Id,ci.Revision,"discovery-reconciled","Reviewed discovery observation "+item.Id,now);
            }
            var state=command.Decision=="accept"?"accepted":"rejected";
            db.Execute("UPDATE discovery_observations SET state=$p2,ci_id=$p3,reviewed_revision=$p4,reviewer_id=$p5,review_note=$p6 WHERE tenant=$p0 AND id=$p1",
                actor.Tenant,item.Id,state,ci?.Id,item.Revision,actor.UserId,command.Note!.Trim());
            db.Execute("INSERT INTO discovery_reviews VALUES ($p0,$p1,$p2,$p3,$p4,$p5,$p6,$p7,$p8,$p9,$p10)",actor.Tenant,item.Id,item.Revision,actor.UserId,command.Decision,command.Note!.Trim(),ci?.Id,ci?.Revision,now,
                JsonSerializer.Serialize(new DiscoveredItem(item.ExternalId,item.Name,item.Kind,item.Criticality)),command.ExpectedCiRevision);
            return DemoReply.Ok(new {item=Load(db,actor.Tenant,item.Id),configuration=ci});
        });
    }

    internal DemoReply History(DemoActor actor)
    {
        if(!CmdbStore.EnterpriseAccess(actor))return Denied();
        return sql.Read(db=>DemoReply.Ok(db.Query("""
            SELECT dependent_id,revision,dependency_id,action,actor_id,changed_at FROM inventory_dependency_history
            WHERE tenant=$p0 ORDER BY changed_at DESC,dependent_id,revision DESC LIMIT 100
            """,r=>new {dependentId=r.GetString(0),revision=r.GetInt32(1),dependencyId=r.GetString(2),action=r.GetString(3),actor=r.GetString(4),at=r.GetInt64(5)},actor.Tenant)));
    }
}
