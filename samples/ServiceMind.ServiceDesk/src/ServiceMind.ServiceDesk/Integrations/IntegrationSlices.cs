using Sinew;

namespace ServiceMind.ServiceDesk.Integrations;

[Access(Callers=CallerKinds.Workload)]
public sealed record IngestMonitoringEvent(string? EventId,string? Service,string? TargetId,string? Severity,string? Summary,string? SignalCode=null):ICommand<DemoReply>;
public sealed class IngestMonitoringEventHandler(MonitoringStore store,ICallerContextAccessor caller):ICommandHandler<IngestMonitoringEvent,DemoReply>
{
    public ValueTask<DemoReply> HandleAsync(IngestMonitoringEvent command,CancellationToken ct)=>new(store.Ingest((DemoActor)caller.Current,command));
}
[Access(Callers=CallerKinds.User)]
public sealed record ReadMonitoringEvents(string? Service):IQuery<DemoReply>;
public sealed class ReadMonitoringEventsHandler(MonitoringStore store,ICallerContextAccessor caller):IQueryHandler<ReadMonitoringEvents,DemoReply>
{
    public ValueTask<DemoReply> HandleAsync(ReadMonitoringEvents query,CancellationToken ct)=>new(store.Read((DemoActor)caller.Current,query.Service));
}
[Access(Callers=CallerKinds.User)]
public sealed record AssessRemediation(string Id):IQuery<DemoReply>;
public sealed class AssessRemediationHandler(RemediationStore store,ICallerContextAccessor caller):IQueryHandler<AssessRemediation,DemoReply>
{
    public ValueTask<DemoReply> HandleAsync(AssessRemediation query,CancellationToken ct)=>new(store.Assessment((DemoActor)caller.Current,query.Id));
}
[Access(Callers=CallerKinds.User)]
public sealed record ReadRemediations(string? Service,string? Id):IQuery<DemoReply>;
public sealed class ReadRemediationsHandler(RemediationStore store,ICallerContextAccessor caller):IQueryHandler<ReadRemediations,DemoReply>
{
    public ValueTask<DemoReply> HandleAsync(ReadRemediations query,CancellationToken ct)=>new(store.Read((DemoActor)caller.Current,query.Service,query.Id));
}
[Access(Callers=CallerKinds.User)]
public sealed record RequestRemediation(string? Id,string? IncidentId,int IncidentRevision,int TargetRevision,string? GraphFingerprint,string? Rationale,string? ProposalId=null):ICommand<DemoReply>;
public sealed class RequestRemediationHandler(RemediationStore store,ICallerContextAccessor caller):ICommandHandler<RequestRemediation,DemoReply>
{
    public ValueTask<DemoReply> HandleAsync(RequestRemediation command,CancellationToken ct)=>new(store.Request((DemoActor)caller.Current,command));
}
[Access(Callers=CallerKinds.User)]
public sealed record ActOnRemediation(string Id,int ExpectedRevision,string? Action,string? Note):ICommand<DemoReply>;
public sealed class ActOnRemediationHandler(RemediationStore store,ICallerContextAccessor caller):ICommandHandler<ActOnRemediation,DemoReply>
{
    public ValueTask<DemoReply> HandleAsync(ActOnRemediation command,CancellationToken ct)=>new(store.Decide((DemoActor)caller.Current,command));
}
