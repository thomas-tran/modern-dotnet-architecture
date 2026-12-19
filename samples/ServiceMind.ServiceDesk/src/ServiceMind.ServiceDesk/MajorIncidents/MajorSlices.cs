using ServiceMind.ServiceDesk.Operations;
using Sinew;

namespace ServiceMind.ServiceDesk.MajorIncidents;

[Access(Callers=CallerKinds.User)]
public sealed record ReadMajorIncidents(string? Service,string? Id=null) : IQuery<DemoReply>;
public sealed class ReadMajorIncidentsHandler(MajorIncidentStore store,ICallerContextAccessor caller) : IQueryHandler<ReadMajorIncidents,DemoReply>
{
    public ValueTask<DemoReply> HandleAsync(ReadMajorIncidents query,CancellationToken ct)=>new(store.Read((DemoActor)caller.Current,query.Service,query.Id));
}
[Access(Callers=CallerKinds.User)]
public sealed record ReadMajorCandidates(string? Service) : IQuery<DemoReply>;
public sealed class ReadMajorCandidatesHandler(MajorIncidentStore store,ICallerContextAccessor caller) : IQueryHandler<ReadMajorCandidates,DemoReply>
{
    public ValueTask<DemoReply> HandleAsync(ReadMajorCandidates query,CancellationToken ct)=>new(store.Candidates((DemoActor)caller.Current,query.Service));
}
[Access(Callers=CallerKinds.User)]
public sealed record DeclareMajorIncident(string Id,string? Service,string? Title,IncidentReference[]? Incidents) : ICommand<DemoReply>;
public sealed class DeclareMajorIncidentHandler(MajorIncidentStore store,ICallerContextAccessor caller) : ICommandHandler<DeclareMajorIncident,DemoReply>
{
    public ValueTask<DemoReply> HandleAsync(DeclareMajorIncident command,CancellationToken ct)=>new(store.Create((DemoActor)caller.Current,command));
}
[Access(Callers=CallerKinds.User)]
public sealed record ActOnMajorIncident(string Id,int ExpectedRevision,string? Action,string? Note,string? Status,IncidentReference[]? Incidents,string? IncidentId) : ICommand<DemoReply>;
public sealed class ActOnMajorIncidentHandler(MajorIncidentStore store,ICallerContextAccessor caller) : ICommandHandler<ActOnMajorIncident,DemoReply>
{
    public ValueTask<DemoReply> HandleAsync(ActOnMajorIncident command,CancellationToken ct)=>new(store.Act((DemoActor)caller.Current,command));
}
[Access(Callers=CallerKinds.User)]
public sealed record ReadMajorPublic(string? Service) : IQuery<DemoReply>;
public sealed class ReadMajorPublicHandler(MajorIncidentStore store,ICallerContextAccessor caller) : IQueryHandler<ReadMajorPublic,DemoReply>
{
    public ValueTask<DemoReply> HandleAsync(ReadMajorPublic query,CancellationToken ct)=>new(store.Public((DemoActor)caller.Current,query.Service));
}
[Access(Callers=CallerKinds.User)]
public sealed record ReadMajorDiagnosis(string Id,int ExpectedRevision) : IQuery<DemoReply>;
public sealed class ReadMajorDiagnosisHandler(MajorDiagnosis diagnosis,ICallerContextAccessor caller) : IQueryHandler<ReadMajorDiagnosis,DemoReply>
{
    public async ValueTask<DemoReply> HandleAsync(ReadMajorDiagnosis query,CancellationToken ct)=>await diagnosis.Suggest((DemoActor)caller.Current,query,ct);
}
[Access(Callers=CallerKinds.User)]
public sealed record ReadRecovery(string Id) : IQuery<DemoReply>;
public sealed class ReadRecoveryHandler(RecoveryStore store,ICallerContextAccessor caller) : IQueryHandler<ReadRecovery,DemoReply>
{
    public ValueTask<DemoReply> HandleAsync(ReadRecovery query,CancellationToken ct)=>new(store.Read((DemoActor)caller.Current,query.Id));
}
[Access(Callers=CallerKinds.User)]
public sealed record ReadRecoveryQueue(string? Service) : IQuery<DemoReply>;
public sealed class ReadRecoveryQueueHandler(RecoveryStore store,ICallerContextAccessor caller) : IQueryHandler<ReadRecoveryQueue,DemoReply>
{
    public ValueTask<DemoReply> HandleAsync(ReadRecoveryQueue query,CancellationToken ct)=>new(store.Queue((DemoActor)caller.Current,query.Service));
}
[Access(Callers=CallerKinds.User)]
public sealed record RequestRecovery(string Id,string MajorId,int ExpectedRevision,string? Diagnosis,string? Guidance,string? ArticleId,int? ArticleRevision,IncidentReference[]? Targets) : ICommand<DemoReply>;
public sealed class RequestRecoveryHandler(RecoveryStore store,ICallerContextAccessor caller) : ICommandHandler<RequestRecovery,DemoReply>
{
    public ValueTask<DemoReply> HandleAsync(RequestRecovery command,CancellationToken ct)=>new(store.Create((DemoActor)caller.Current,command));
}
[Access(Callers=CallerKinds.User)]
public sealed record ActOnRecovery(string Id,int ExpectedRevision,string? Action,string? Note) : ICommand<DemoReply>;
public sealed class ActOnRecoveryHandler(RecoveryStore store,ICallerContextAccessor caller) : ICommandHandler<ActOnRecovery,DemoReply>
{
    public ValueTask<DemoReply> HandleAsync(ActOnRecovery command,CancellationToken ct)=>new(store.Decide((DemoActor)caller.Current,command));
}
