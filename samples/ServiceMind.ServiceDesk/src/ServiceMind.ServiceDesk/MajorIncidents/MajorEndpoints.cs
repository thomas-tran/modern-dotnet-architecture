using Sinew;
using static ServiceMind.ServiceDesk.DispatchHttp;

namespace ServiceMind.ServiceDesk.MajorIncidents;

internal static class MajorEndpoints
{
    internal static void MapMajorIncidents(this RouteGroupBuilder api)
    {
        var major=api.MapGroup("/major-incidents");
        major.MapGet("",async(string? service,IDispatcher dispatcher,CancellationToken ct)=>ToHttp(await dispatcher.TrySendAsync(new ReadMajorIncidents(service),ct)));
        major.MapGet("/candidates",async(string? service,IDispatcher dispatcher,CancellationToken ct)=>ToHttp(await dispatcher.TrySendAsync(new ReadMajorCandidates(service),ct)));
        major.MapGet("/public",async(string? service,IDispatcher dispatcher,CancellationToken ct)=>ToHttp(await dispatcher.TrySendAsync(new ReadMajorPublic(service),ct)));
        major.MapGet("/{id}",async(string id,IDispatcher dispatcher,CancellationToken ct)=>ToHttp(await dispatcher.TrySendAsync(new ReadMajorIncidents(null,id),ct)));
        major.MapPost("",async(DeclareMajorIncident command,IDispatcher dispatcher,CancellationToken ct)=>ToHttp(await dispatcher.TrySendAsync(command,ct)));
        major.MapPost("/{id}/actions",async(string id,ActOnMajorIncident command,IDispatcher dispatcher,CancellationToken ct)=>ToHttp(await dispatcher.TrySendAsync(command with {Id=id},ct)));
        major.MapGet("/{id}/diagnosis",async(string id,int revision,IDispatcher dispatcher,CancellationToken ct)=>ToHttp(await dispatcher.TrySendAsync(new ReadMajorDiagnosis(id,revision),ct)));
        var recovery=api.MapGroup("/recovery-workflows");
        recovery.MapGet("",async(string? service,IDispatcher dispatcher,CancellationToken ct)=>ToHttp(await dispatcher.TrySendAsync(new ReadRecoveryQueue(service),ct)));
        recovery.MapGet("/{id}",async(string id,IDispatcher dispatcher,CancellationToken ct)=>ToHttp(await dispatcher.TrySendAsync(new ReadRecovery(id),ct)));
        recovery.MapPost("",async(RequestRecovery command,IDispatcher dispatcher,CancellationToken ct)=>ToHttp(await dispatcher.TrySendAsync(command,ct)));
        recovery.MapPost("/{id}/actions",async(string id,ActOnRecovery command,IDispatcher dispatcher,CancellationToken ct)=>ToHttp(await dispatcher.TrySendAsync(command with {Id=id},ct)));
    }
}
