namespace ServiceMind.ServiceDesk.Automation;

internal sealed record AutomationRecipe(string Id,string Service,string Signal,string Name,string Description,string Verification,string[] RuleTerms,bool RequiresProposal);

internal static class RecipeCatalog
{
    internal const string Version="recipe-catalog-v1";
    internal const string General="general-health";
    internal static readonly AutomationRecipe[] All=[
        new("restart-vpn-gateway","vpn",General,"Restart VPN gateway","Restart the explicitly allowlisted gateway.","Provider verifies service health.",[],false),
        new("recycle-payroll-worker","payroll",General,"Recycle payroll worker","Recycle the explicitly allowlisted worker.","Provider verifies service health.",[],false),
        new("refresh-vpn-session-cache-v1","vpn","vpn-auth-health","Refresh VPN session cache","Refresh transient session metadata for the managed gateway. Preserve credentials, grants and access policy.","Provider checks authentication and session health for the approved target.",["session","sessions","token","tokens","metadata","login","logins"],true),
        new("reload-vpn-trust-cache-v1","vpn","vpn-auth-health","Reload VPN trust cache","Reload an already installed, approved trust bundle. Do not issue, replace or export certificates.","Provider checks the current trust chain and gateway health.",["certificate","certificates","trust","chain","issuer","x509","tls"],true),
        new("refresh-payroll-status-cache-v1","payroll","payroll-status-health","Refresh payroll status cache","Refresh the read-only status reporting cache. Preserve payroll records, payments and workflow state.","Provider verifies freshness of the status view and service health.",["cache","cached","dashboard","stale","snapshot","display","freshness"],true),
        new("recycle-payroll-status-worker-v1","payroll","payroll-status-health","Recycle payroll status worker","Recycle an isolated status-reporting process. Do not restart payment processing or replay payroll jobs.","Provider checks status worker heartbeat and reporting health.",["worker","process","heartbeat","stalled","hung","unresponsive","reporter"],true)
    ];
    internal static string Default(string service)=>service=="vpn"?"restart-vpn-gateway":"recycle-payroll-worker";
    internal static AutomationRecipe? Find(string id)=>All.FirstOrDefault(r=>r.Id==id);
    internal static string? AdvancedSignal(string service)=>service switch {"vpn"=>"vpn-auth-health","payroll"=>"payroll-status-health",_=>null};
    internal static bool ValidSignal(string service,string signal)=>signal==General||signal==AdvancedSignal(service);
    internal static AutomationRecipe[] Candidates(string service,string signal,string targetKind)=>All.Where(r=>r.Service==service&&r.Signal==signal&&
        (!r.RequiresProposal||targetKind is "infrastructure" or "application")).ToArray();
}
