using System.Net;
using System.Net.Http.Headers;
using Azure.Core;
using Azure.Identity;
using ServiceMind.ServiceDesk.Automation;

namespace ServiceMind.ServiceDesk.Integrations;

internal sealed record RemediationOperation(string Tenant,string Operation,string Service,string TargetId,string Recipe);
internal sealed record RemediationResult(string Tenant,string Operation,string Service,string TargetId,string Recipe,string State,bool Healthy,string? Reference);

internal interface IRemediationProvider
{
    bool Enabled { get; }
    bool HasTargets(string recipe);
    bool Allows(string service,string targetId,string recipe);
    Task<RemediationResult?> Find(RemediationOperation operation,CancellationToken ct);
    Task<RemediationResult> Apply(RemediationOperation operation,CancellationToken ct);
}

internal sealed class DisabledRemediationProvider : IRemediationProvider
{
    public bool Enabled=>false;
    public bool HasTargets(string recipe)=>false;
    public bool Allows(string service,string targetId,string recipe)=>false;
    public Task<RemediationResult?> Find(RemediationOperation operation,CancellationToken ct)=>throw new InvalidOperationException("Remediation provider is disabled.");
    public Task<RemediationResult> Apply(RemediationOperation operation,CancellationToken ct)=>throw new InvalidOperationException("Remediation provider is disabled.");
}

internal sealed class HttpRemediationProvider : IRemediationProvider,IDisposable
{
    private readonly HttpClient client;
    private readonly TokenCredential? credential;
    private readonly string? scope;
    private readonly string? fixtureToken;
    private readonly Dictionary<string,HashSet<string>> allowed;

    public HttpRemediationProvider(IConfiguration config,bool integration)
    {
        var origin=ProductionProfile.Required(config["Remediation:BaseUrl"],"Remediation:BaseUrl");
        if(!Uri.TryCreate(origin,UriKind.Absolute,out var address)||(address.Scheme!="https"&&!(integration&&address.Scheme=="http"&&address.Host=="127.0.0.1"))||
            address.PathAndQuery!="/"||address.UserInfo.Length!=0||address.Fragment.Length!=0)
            throw new InvalidOperationException("Configure a fixed HTTPS remediation origin in production.");
        allowed=RecipeCatalog.All.ToDictionary(recipe=>recipe.Id,recipe=>(config[recipe.RequiresProposal?$"Remediation:RecipeTargets:{recipe.Id}":$"Remediation:AllowedTargets:{recipe.Service}"]??"").Split(',',StringSplitOptions.TrimEntries|StringSplitOptions.RemoveEmptyEntries).ToHashSet(StringComparer.Ordinal));
        if(allowed.Values.SelectMany(ids=>ids).Any(id=>!RequestId.IsValid(id)))throw new InvalidOperationException("Remediation target identifiers must be valid managed configuration IDs.");
        if(integration)fixtureToken=ProductionProfile.Required(config["Remediation:FixtureToken"],"Remediation:FixtureToken");
        else
        {
            scope=ProductionProfile.Required(config["Remediation:Scope"],"Remediation:Scope");
            if(!scope.EndsWith("/.default",StringComparison.Ordinal))throw new InvalidOperationException("Configure the remediation provider audience with a /.default scope.");
            var clientId=config["ServiceMind:ManagedIdentityClientId"];
            credential=new ManagedIdentityCredential(string.IsNullOrWhiteSpace(clientId)?ManagedIdentityId.SystemAssigned:ManagedIdentityId.FromUserAssignedClientId(clientId));
        }
        client=new HttpClient(new SocketsHttpHandler {AllowAutoRedirect=false}){BaseAddress=address,Timeout=TimeSpan.FromSeconds(8),MaxResponseContentBufferSize=16384};
    }

    public bool Enabled=>true;
    public bool HasTargets(string recipe)=>allowed.TryGetValue(recipe,out var ids)&&ids.Count>0;
    public bool Allows(string service,string targetId,string recipe)=>RecipeCatalog.Find(recipe)?.Service==service&&allowed.TryGetValue(recipe,out var ids)&&ids.Contains(targetId);

    public async Task<RemediationResult?> Find(RemediationOperation operation,CancellationToken ct)
    {
        using var response=await Send(HttpMethod.Get,operation,ct);
        return response.StatusCode==HttpStatusCode.NotFound?null:await Read(response,operation,ct);
    }
    public async Task<RemediationResult> Apply(RemediationOperation operation,CancellationToken ct)
    {
        if(!Allows(operation.Service,operation.TargetId,operation.Recipe))throw new InvalidDataException("Remediation recipe and target are not permitted by the connector.");
        using var response=await Send(HttpMethod.Put,operation,ct);
        return await Read(response,operation,ct);
    }
    private async Task<HttpResponseMessage> Send(HttpMethod method,RemediationOperation operation,CancellationToken ct)
    {
        using var request=new HttpRequestMessage(method,$"v1/tenants/{Uri.EscapeDataString(operation.Tenant)}/remediations/{Uri.EscapeDataString(operation.Operation)}");
        if(method==HttpMethod.Put)request.Content=JsonContent.Create(operation);
        var token=credential is not null?(await credential.GetTokenAsync(new TokenRequestContext([scope!]),ct)).Token:fixtureToken;
        request.Headers.Authorization=new AuthenticationHeaderValue("Bearer",token);
        return await client.SendAsync(request,ct);
    }
    private static async Task<RemediationResult> Read(HttpResponseMessage response,RemediationOperation operation,CancellationToken ct)
    {
        response.EnsureSuccessStatusCode();
        var result=await response.Content.ReadFromJsonAsync<RemediationResult>(cancellationToken:ct);
        if(result is null||result.Tenant!=operation.Tenant||result.Operation!=operation.Operation||result.Service!=operation.Service||result.TargetId!=operation.TargetId||result.Recipe!=operation.Recipe||
            result.State is not ("pending" or "succeeded" or "failed")||(result.Healthy&&result.State!="succeeded")||
            ((result.State=="succeeded"||result.Reference is not null)&&!RequestId.IsValid(result.Reference)))
            throw new InvalidDataException("Provider evidence does not identify the exact approved operation and target.");
        return result;
    }
    public void Dispose()=>client.Dispose();
}

internal sealed class SimulatedRemediationProvider : IRemediationProvider
{
    private readonly Sql sql;
    private readonly TimeProvider clock;
    internal SimulatedRemediationProvider(Sql sql,TimeProvider clock)=>(this.sql,this.clock)=(sql,clock);
    internal void Initialise()=>sql.Write(db=>db.Execute("""
        CREATE TABLE IF NOT EXISTS simulated_remediation (
            tenant TEXT NOT NULL,operation TEXT NOT NULL,service TEXT NOT NULL,target_id TEXT NOT NULL,recipe TEXT NOT NULL,
            reference TEXT NOT NULL,created_at BIGINT NOT NULL,PRIMARY KEY(tenant,operation));
        """));
    public bool Enabled=>true;
    public bool HasTargets(string recipe)=>RecipeCatalog.Find(recipe) is not null;
    public bool Allows(string service,string targetId,string recipe)=>RecipeCatalog.Find(recipe)?.Service==service&&RequestId.IsValid(targetId);
    public Task<RemediationResult?> Find(RemediationOperation operation,CancellationToken ct)=>Task.FromResult(sql.Read(db=>Load(db,operation)));
    public Task<RemediationResult> Apply(RemediationOperation operation,CancellationToken ct)=>Task.FromResult(sql.Write(db=>
    {
        if(Load(db,operation) is { } prior)return prior;
        db.Execute("INSERT INTO simulated_remediation VALUES ($p0,$p1,$p2,$p3,$p4,$p5,$p6)",operation.Tenant,operation.Operation,operation.Service,operation.TargetId,operation.Recipe,
            "sim-"+operation.Operation,clock.GetUtcNow().ToUnixTimeSeconds());
        return Load(db,operation)!;
    }));
    private RemediationResult? Load(Sql.Session db,RemediationOperation operation)
    {
        var row=db.Query("SELECT service,target_id,recipe,reference,created_at FROM simulated_remediation WHERE tenant=$p0 AND operation=$p1",
            r=>new {Service=r.GetString(0),Target=r.GetString(1),Recipe=r.GetString(2),Reference=r.GetString(3),Created=r.GetInt64(4)},operation.Tenant,operation.Operation).SingleOrDefault();
        if(row is null)return null;
        if(row.Service!=operation.Service||row.Target!=operation.TargetId||row.Recipe!=operation.Recipe)throw new InvalidDataException("Simulated operation identity conflict.");
        return new(operation.Tenant,operation.Operation,row.Service,row.Target,row.Recipe,"succeeded",clock.GetUtcNow().ToUnixTimeSeconds()>=row.Created+2,row.Reference);
    }
}
