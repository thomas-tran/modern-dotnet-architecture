using Sinew;

namespace ServiceMind.ServiceDesk.Operations;

[Access(Callers = CallerKinds.User)]
public sealed record ReadConfiguration(string? Service,string? Id = null) : IQuery<DemoReply>;
public sealed class ReadConfigurationHandler(CmdbStore store,ICallerContextAccessor caller) : IQueryHandler<ReadConfiguration,DemoReply>
{
    public ValueTask<DemoReply> HandleAsync(ReadConfiguration query,CancellationToken ct) => new(store.Read((DemoActor)caller.Current,query.Service,query.Id));
}
[Access(Callers = CallerKinds.User)]
public sealed record CreateCi(string Id,string? Service,string? Name,string? Kind,string? Criticality) : ICommand<DemoReply>;
public sealed class CreateCiHandler(CmdbStore store,ICallerContextAccessor caller) : ICommandHandler<CreateCi,DemoReply>
{
    public ValueTask<DemoReply> HandleAsync(CreateCi command,CancellationToken ct) => new(store.Create((DemoActor)caller.Current,command));
}
[Access(Callers = CallerKinds.User)]
public sealed record UpdateCi(string Id,int ExpectedRevision,string? Name,string? Criticality,string? State) : ICommand<DemoReply>;
public sealed class UpdateCiHandler(CmdbStore store,ICallerContextAccessor caller) : ICommandHandler<UpdateCi,DemoReply>
{
    public ValueTask<DemoReply> HandleAsync(UpdateCi command,CancellationToken ct) => new(store.Update((DemoActor)caller.Current,command));
}
[Access(Callers = CallerKinds.User)]
public sealed record UpdateDependency(string Id,int ExpectedRevision,string DependencyId,bool Add,int? ExpectedDependencyRevision=null) : ICommand<DemoReply>;
public sealed class UpdateDependencyHandler(CmdbStore store,ICallerContextAccessor caller) : ICommandHandler<UpdateDependency,DemoReply>
{
    public ValueTask<DemoReply> HandleAsync(UpdateDependency command,CancellationToken ct) => new(store.Dependency((DemoActor)caller.Current,command));
}
[Access(Callers = CallerKinds.User)]
public sealed record ReadProblems(string? Service,string? Id = null) : IQuery<DemoReply>;
public sealed class ReadProblemsHandler(ProblemStore store,ICallerContextAccessor caller) : IQueryHandler<ReadProblems,DemoReply>
{
    public ValueTask<DemoReply> HandleAsync(ReadProblems query,CancellationToken ct) => new(store.Read((DemoActor)caller.Current,query.Service,query.Id));
}
[Access(Callers = CallerKinds.User)]
public sealed record CorrelateIncidents(string? Service,string? AnchorId) : IQuery<DemoReply>;
public sealed class CorrelateIncidentsHandler(ProblemStore store,ICallerContextAccessor caller) : IQueryHandler<CorrelateIncidents,DemoReply>
{
    public ValueTask<DemoReply> HandleAsync(CorrelateIncidents query,CancellationToken ct) => new(store.Correlate((DemoActor)caller.Current,query.Service,query.AnchorId));
}
[Access(Callers = CallerKinds.User)]
public sealed record CreateProblem(string Id,string? Service,string? Title,IncidentReference[]? Incidents) : ICommand<DemoReply>;
public sealed class CreateProblemHandler(ProblemStore store,ICallerContextAccessor caller) : ICommandHandler<CreateProblem,DemoReply>
{
    public ValueTask<DemoReply> HandleAsync(CreateProblem command,CancellationToken ct) => new(store.Create((DemoActor)caller.Current,command));
}
[Access(Callers = CallerKinds.User)]
public sealed record ActOnProblem(string Id,int ExpectedRevision,string? Action,string? Cause,string? Workaround,string? Resolution) : ICommand<DemoReply>;
public sealed class ActOnProblemHandler(ProblemStore store,ICallerContextAccessor caller) : ICommandHandler<ActOnProblem,DemoReply>
{
    public ValueTask<DemoReply> HandleAsync(ActOnProblem command,CancellationToken ct) => new(store.Act((DemoActor)caller.Current,command));
}
[Access(Callers = CallerKinds.User)]
public sealed record ReadChanges(string? Service,string? Id = null) : IQuery<DemoReply>;
public sealed class ReadChangesHandler(ChangeStore store,ICallerContextAccessor caller) : IQueryHandler<ReadChanges,DemoReply>
{
    public ValueTask<DemoReply> HandleAsync(ReadChanges query,CancellationToken ct) => new(store.Read((DemoActor)caller.Current,query.Service,query.Id));
}
[Access(Callers = CallerKinds.User)]
public sealed record CreateChange(string Id,string CiId,string? ProblemId,ChangeTerms? Terms) : ICommand<DemoReply>;
public sealed class CreateChangeHandler(ChangeStore store,ICallerContextAccessor caller) : ICommandHandler<CreateChange,DemoReply>
{
    public ValueTask<DemoReply> HandleAsync(CreateChange command,CancellationToken ct) => new(store.Create((DemoActor)caller.Current,command));
}
[Access(Callers = CallerKinds.User)]
public sealed record ReviseChange(string Id,int ExpectedRevision,ChangeTerms? Terms) : ICommand<DemoReply>;
public sealed class ReviseChangeHandler(ChangeStore store,ICallerContextAccessor caller) : ICommandHandler<ReviseChange,DemoReply>
{
    public ValueTask<DemoReply> HandleAsync(ReviseChange command,CancellationToken ct) => new(store.Revise((DemoActor)caller.Current,command));
}
[Access(Callers = CallerKinds.User)]
public sealed record ActOnChange(string Id,int ExpectedRevision,string? Action,string? Note) : ICommand<DemoReply>;
public sealed class ActOnChangeHandler(ChangeStore store,ICallerContextAccessor caller) : ICommandHandler<ActOnChange,DemoReply>
{
    public ValueTask<DemoReply> HandleAsync(ActOnChange command,CancellationToken ct) => new(store.Act((DemoActor)caller.Current,command));
}
[Access(Callers = CallerKinds.User)]
public sealed record ReadOperationsAdvice(string Kind,string Id,int ExpectedRevision) : IQuery<DemoReply>;
public sealed class ReadOperationsAdviceHandler(OperationsAdvice advice,ICallerContextAccessor caller) : IQueryHandler<ReadOperationsAdvice,DemoReply>
{
    public async ValueTask<DemoReply> HandleAsync(ReadOperationsAdvice query,CancellationToken ct) => await advice.Suggest((DemoActor)caller.Current,query,ct);
}
