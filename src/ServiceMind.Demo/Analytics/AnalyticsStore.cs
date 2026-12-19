using System.Data.Common;
using static ServiceMind.Demo.Analytics.AnalyticsScope;

namespace ServiceMind.Demo.Analytics;

public sealed class AnalyticsStore
{
    private readonly Sql sql;
    private readonly TimeProvider clock;
    internal AnalyticsStore(Sql sql,TimeProvider clock)=>(this.sql,this.clock)=(sql,clock);

    internal DemoReply Dashboard(DemoActor actor,ReadAnalytics query)
    {
        var scope=Create(actor,query.Scope,query.Service,query.Days,clock.GetUtcNow().ToUnixTimeSeconds());
        if(scope is null)return DemoReply.Reject(403,"The dashboard scope is unavailable for this caller or selection.");
        return sql.Read(db=>
        {
            var args=scope.Parameters(scope.Since,scope.AsOf);
            var summary=db.Query(Cohort+" SELECT "+Measures+" FROM cohort",r=>Metrics(r,0),args).Single();
            var groups=db.Query(Cohort+" SELECT service,queue,"+Measures+" FROM cohort GROUP BY service,queue ORDER BY service,queue",
                r=>new {service=r.GetString(0),queue=r.GetString(1),metrics=Metrics(r,2)},args);
            var trend=db.Query(Cohort+"""
                 SELECT opened_at/86400 AS day,COUNT(*),SUM(CASE WHEN state='verified' THEN 1 ELSE 0 END)
                 FROM cohort GROUP BY day ORDER BY day
                """,r=>new {day=r.GetInt64(0)*86400,opened=Count(r,1),verified=Count(r,2)},args);
            var timing=db.Query(Cohort+"""
                , durations AS (
                    SELECT 'response' AS kind,responded_at-opened_at AS seconds FROM cohort WHERE responded_at>=opened_at AND responded_at<=$p8
                    UNION ALL SELECT 'resolution',verified_at-opened_at FROM cohort WHERE verified_at>=opened_at AND verified_at<=$p8
                ), ordered AS (
                    SELECT kind,seconds,ROW_NUMBER() OVER(PARTITION BY kind ORDER BY seconds) AS n,COUNT(*) OVER(PARTITION BY kind) AS total FROM durations
                )
                SELECT kind,MAX(total),MIN(CASE WHEN n*100>=total*50 THEN seconds END),MIN(CASE WHEN n*100>=total*95 THEN seconds END)
                FROM ordered GROUP BY kind ORDER BY kind
                """,r=>new {kind=r.GetString(0),samples=Count(r,1),p50Seconds=r.GetInt64(2),p95Seconds=r.GetInt64(3)},args);
            return DemoReply.Ok(new {scope=scope.Name,service=scope.Service,since=scope.Since,asOf=scope.AsOf,summary,groups,trend,timing,
                operations=Operations(db,scope)});
        });
    }

    private const string Measures="""
        COUNT(*),COALESCE(SUM(CASE WHEN state<>'verified' THEN 1 ELSE 0 END),0),
        COALESCE(SUM(CASE WHEN state<>'verified' AND priority='p1' THEN 1 ELSE 0 END),0),
        COALESCE(SUM(CASE WHEN responded_at IS NOT NULL AND responded_at<=response_due THEN 1 ELSE 0 END),0),
        COALESCE(SUM(CASE WHEN responded_at>response_due OR (responded_at IS NULL AND response_due<$p8) THEN 1 ELSE 0 END),0),
        COALESCE(SUM(CASE WHEN responded_at IS NULL AND response_due<$p8 THEN 1 ELSE 0 END),0),
        COALESCE(SUM(CASE WHEN verified_at IS NOT NULL AND verified_at<=resolution_due THEN 1 ELSE 0 END),0),
        COALESCE(SUM(CASE WHEN verified_at>resolution_due OR (verified_at IS NULL AND resolution_due<$p8) THEN 1 ELSE 0 END),0),
        COALESCE(SUM(CASE WHEN verified_at IS NULL AND resolution_due<$p8 THEN 1 ELSE 0 END),0),
        COALESCE(SUM(CASE WHEN verified_at IS NOT NULL THEN 1 ELSE 0 END),0)
        """;

    private static IncidentMetrics Metrics(DbDataReader r,int offset)=>new(Count(r,offset),Count(r,offset+1),Count(r,offset+2),
        Count(r,offset+3),Count(r,offset+4),Count(r,offset+5),Count(r,offset+6),Count(r,offset+7),Count(r,offset+8),Count(r,offset+9));
    internal static long Count(DbDataReader r,int i)=>Convert.ToInt64(r.GetValue(i));

    private static List<ModuleMetric> Operations(Sql.Session db,AnalyticsScope scope)
    {
        if(!scope.Enterprise&&!scope.Network&&!scope.Payroll)return [];
        var results=db.Query("""
            WITH operational AS (
                SELECT 'problems' AS module,service,state,created_at FROM ops_problems WHERE tenant=$p0
                UNION ALL SELECT 'changes',service,state,created_at FROM ops_changes WHERE tenant=$p0
                UNION ALL SELECT 'major-incidents',service,state,created_at FROM major_incidents WHERE tenant=$p0
                UNION ALL SELECT 'recovery-workflows',m.service,r.state,r.created_at FROM recovery_runs r JOIN major_incidents m ON m.tenant=r.tenant AND m.id=r.major_id WHERE r.tenant=$p0
                UNION ALL SELECT 'managed-remediation',r.service,r.state,r.created_at FROM remediation_runs r JOIN desk_incidents i ON i.tenant=r.tenant AND i.id=r.incident_id
                    WHERE r.tenant=$p0 AND ($p6=1 OR i.queue=CASE r.service WHEN 'vpn' THEN 'network-support' ELSE 'payroll-support' END)
            ) SELECT module,service,state,COUNT(*) FROM operational
            WHERE ($p1='' OR service=$p1) AND (($p2=1 AND service='vpn') OR ($p3=1 AND service='payroll')) AND created_at BETWEEN $p4 AND $p5
            GROUP BY module,service,state ORDER BY module,service,state
            """,r=>new ModuleMetric(r.GetString(0),r.GetString(1),r.GetString(2),Count(r,3)),scope.Tenant,scope.Service,scope.Enterprise||scope.Network,scope.Enterprise||scope.Payroll,scope.Since,scope.AsOf,scope.Enterprise);
        results.AddRange(db.Query("""
            SELECT service,state,COUNT(*) FROM ops_ci WHERE tenant=$p0 AND ($p1='' OR service=$p1)
            AND (($p2=1 AND service='vpn') OR ($p3=1 AND service='payroll')) GROUP BY service,state ORDER BY service,state
            """,r=>new ModuleMetric("configuration-inventory",r.GetString(0),r.GetString(1),Count(r,2)),scope.Tenant,scope.Service,scope.Enterprise||scope.Network,scope.Enterprise||scope.Payroll));
        if(scope.Enterprise&&scope.Service=="")
        {
            results.AddRange(db.Query("""
                SELECT CASE WHEN d.outcome='declined' THEN 'declined' WHEN f.received_at IS NOT NULL THEN 'received'
                    WHEN f.dispatched_at IS NOT NULL THEN 'dispatched' WHEN d.outcome='approved' THEN 'pending-dispatch' ELSE 'pending-review' END AS state,COUNT(*)
                FROM equipment_requests r LEFT JOIN equipment_decisions d ON d.tenant=r.tenant AND d.request_id=r.id AND d.revision=r.revision
                LEFT JOIN equipment_dispatch f ON f.tenant=r.tenant AND f.request_id=r.id AND f.revision=r.revision
                WHERE r.tenant=$p0 AND r.created_at BETWEEN $p1 AND $p2 GROUP BY state ORDER BY state
                """,r=>new ModuleMetric("equipment-requests","all",r.GetString(0),Count(r,1)),scope.Tenant,scope.Since,scope.AsOf));
            results.AddRange(db.Query("SELECT state,COUNT(*) FROM plans WHERE tenant=$p0 AND changed BETWEEN $p1 AND $p2 GROUP BY state ORDER BY state",
                r=>new ModuleMetric("onboarding-updated","all",r.GetString(0),Count(r,1)),scope.Tenant,scope.Since,scope.AsOf));
        }
        return results;
    }
}

internal sealed record IncidentMetrics(long Total,long Active,long Critical,long ResponseMet,long ResponseBreached,long ResponseOverdue,
    long ResolutionMet,long ResolutionBreached,long ResolutionOverdue,long Verified);
internal sealed record ModuleMetric(string Module,string Service,string State,long Count);
