using ServiceMind.ServiceDesk.Operations;
using ServiceMind.ServiceDesk.Desk;

namespace ServiceMind.ServiceDesk.Analytics;

internal sealed record AnalyticsScope(string Name,string Tenant,string Service,bool Enterprise,bool Desk,bool Network,bool Payroll,string Owner,int Days,long AsOf)
{
    internal static AnalyticsScope? Create(DemoActor actor,string? scope,string? service,int days,long asOf)
    {
        if (scope is not ("enterprise" or "queue" or "mine") || (service is not null && !OperationsData.IsService(service)) || days is not (7 or 30 or 90)) return null;
        var enterprise=scope=="enterprise" && actor.IsAnalyticsViewer;
        var queue=scope=="queue" && DeskAccess.AnySupport(actor);
        var mine=scope=="mine" && actor.IsEmployee;
        if (!enterprise && !queue && !mine) return null;
        var desk=queue&&DeskAccess.CanHandle(actor,DeskAccess.ServiceDesk);
        var network=queue&&DeskAccess.CanHandle(actor,DeskAccess.NetworkSupport);
        var payroll=queue&&DeskAccess.CanHandle(actor,DeskAccess.PayrollSupport);
        if(queue&&!desk&&((service=="vpn"&&!network)||(service=="payroll"&&!payroll)))return null;
        return new(scope,actor.Tenant,service??"",enterprise,desk,network,payroll,mine?actor.UserId!:"",days,asOf);
    }

    internal long Since=>AsOf-Days*86400L;
    internal object?[] Parameters(long since,long through)=>[Tenant,Service,Enterprise,Desk,Network,Payroll,Owner,since,through];

    // Every analytics query uses the same permission-filtered projection. No incident text or owner data is selected.
    internal const string Cohort="""
        WITH cohort AS (
            SELECT i.id,i.service,i.queue,i.priority,i.state,i.opened_at,
                CASE WHEN i.responded_at<=$p8 THEN i.responded_at ELSE NULL END AS responded_at,
                CASE WHEN i.verified_at<=$p8 THEN i.verified_at ELSE NULL END AS verified_at,i.response_due,
                COALESCE(s.original_priority,CASE i.impact WHEN 'organisation' THEN 'p1' WHEN 'multiple' THEN 'p2' ELSE 'p3' END) AS original_priority,
                COALESCE(s.resolution_due,i.opened_at+CASE i.impact WHEN 'organisation' THEN 14400 WHEN 'multiple' THEN 86400 ELSE 259200 END) AS resolution_due,
                CASE WHEN c.calendar_version IS NULL AND i.owner_id NOT LIKE 'monitor:%' THEN 1 ELSE 0 END AS forecast_eligible
            FROM desk_incidents i LEFT JOIN incident_sla s ON s.tenant=i.tenant AND s.incident_id=i.id
            LEFT JOIN sla_policy_calendar c ON c.tenant=i.tenant AND c.service=i.service AND c.priority=s.original_priority AND c.policy_version=s.policy_version
            WHERE i.tenant=$p0 AND ($p1='' OR i.service=$p1)
              AND ($p2=1 OR ($p3=1 AND i.queue='service-desk') OR ($p4=1 AND i.queue='network-support') OR ($p5=1 AND i.queue='payroll-support') OR ($p6<>'' AND i.owner_id=$p6))
              AND i.opened_at >= $p7 AND i.opened_at <= $p8
        )
        """;
}
