using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace ServiceMind.ServiceDesk.Paging;

internal interface IPagingProvider
{
    string? Route(string queue);
    Task<PagingResult> Send(PageDelivery item,CancellationToken ct);
}

internal sealed class DisabledPagingProvider:IPagingProvider
{
    public string? Route(string queue)=>null;
    public Task<PagingResult> Send(PageDelivery item,CancellationToken ct)=>throw new InvalidOperationException("Paging provider is disabled.");
}

internal sealed class SimulatedPagingProvider(Sql sql):IPagingProvider
{
    internal void Initialise()=>sql.Write(db=>db.Execute("""
        CREATE TABLE IF NOT EXISTS simulated_pages (
            dedup_key TEXT NOT NULL,action TEXT NOT NULL,queue TEXT NOT NULL,
            PRIMARY KEY(dedup_key,action));
        """));
    public string? Route(string queue)=>"simulated-"+queue;
    public Task<PagingResult> Send(PageDelivery item,CancellationToken ct)=>Task.FromResult(sql.Write(db=>
    {
        db.Execute("INSERT INTO simulated_pages VALUES ($p0,$p1,$p2) ON CONFLICT DO NOTHING",item.DedupKey,item.Action,item.Queue);
        return new PagingResult("accepted","Local paging simulator accepted the event.");
    }));
}

internal sealed class PagerDutyProvider:IPagingProvider,IDisposable
{
    private readonly HttpClient http;
    private readonly Dictionary<string,string> routes;
    internal PagerDutyProvider(IConfiguration config,bool integration)
    {
        routes=new[]{"network-on-call","payroll-on-call"}.Where(q=>!string.IsNullOrWhiteSpace(config[$"Paging:RoutingKeys:{q}"]))
            .ToDictionary(q=>q,q=>config[$"Paging:RoutingKeys:{q}"]!);
        if(routes.Count==0||routes.Values.Any(key=>key.Length!=32||!key.All(char.IsAsciiLetterOrDigit))||routes.Values.Distinct().Count()!=routes.Count)
            throw new InvalidOperationException("Configure distinct 32-character paging integration keys per enabled queue.");
        Uri endpoint=new("https://events.pagerduty.com/v2/enqueue");
        if(integration)
        {
            var origin=config["Paging:FixtureOrigin"];
            if(!Uri.TryCreate(origin,UriKind.Absolute,out var address)||address.Scheme!="http"||address.Host!="127.0.0.1"||address.PathAndQuery!="/"||address.UserInfo.Length!=0||address.Fragment.Length!=0)
                throw new InvalidOperationException("The paging integration fixture must use loopback.");
            endpoint=new Uri(address,"v2/enqueue");
        }
        http=new HttpClient(new SocketsHttpHandler{AllowAutoRedirect=false,UseCookies=false}){BaseAddress=endpoint,Timeout=TimeSpan.FromSeconds(8),MaxResponseContentBufferSize=8192};
    }
    public string? Route(string queue)=>routes.TryGetValue(queue,out var key)?Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key))):null;
    public async Task<PagingResult> Send(PageDelivery item,CancellationToken ct)
    {
        if(!routes.TryGetValue(item.Queue,out var key)||Route(item.Queue)!=item.RouteFingerprint)
            return new("blocked","The configured route changed before dispatch.");
        // Identify the record without exposing symptoms, payroll content, user names or other incident fields.
        object body=item.Action=="trigger"
            ?new {routing_key=key,event_action=item.Action,dedup_key=item.DedupKey,payload=new {summary="ServiceMind critical incident "+item.DedupKey,source="ServiceMind",severity="critical",component=item.Queue}}
            :new {routing_key=key,event_action=item.Action,dedup_key=item.DedupKey};
        using var response=await http.PostAsJsonAsync("",body,ct);
        if(response.StatusCode==HttpStatusCode.TooManyRequests)
        {
            var retryAfter=response.Headers.RetryAfter;
            var delay=retryAfter?.Delta?.TotalSeconds??(retryAfter?.Date is { } date ? (date-DateTimeOffset.UtcNow).TotalSeconds : 10);
            if(delay>600)return new("blocked","Paging provider requested a retry beyond the bounded delivery interval; investigate the original key.");
            return new("retry","Paging provider rate-limited the request.",(long)Math.Clamp(Math.Ceiling(delay),2,600));
        }
        if(response.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            return new("failed","Paging provider rejected the event or integration credentials.");
        if(response.StatusCode!=HttpStatusCode.Accepted)
            return new("uncertain","Paging response did not establish acceptance; inspect the original key.");
        using var payload=JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
        if(payload.RootElement.ValueKind!=JsonValueKind.Object||
            !payload.RootElement.TryGetProperty("status",out var status)||status.ValueKind!=JsonValueKind.String||status.GetString()!="success"||
            !payload.RootElement.TryGetProperty("dedup_key",out var dedup)||dedup.ValueKind!=JsonValueKind.String||dedup.GetString()!=item.DedupKey)
            return new("uncertain","Paging acceptance could not be attributed to the original key.");
        return new("accepted","PagerDuty Events API accepted the event for the original key.");
    }
    public void Dispose()=>http.Dispose();
}
