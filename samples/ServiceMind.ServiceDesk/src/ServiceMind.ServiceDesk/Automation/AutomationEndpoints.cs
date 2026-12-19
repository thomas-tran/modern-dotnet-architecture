using Sinew;
using static ServiceMind.ServiceDesk.DispatchHttp;

namespace ServiceMind.ServiceDesk.Automation;

[Access(Callers=CallerKinds.User)]
public sealed record ReadAutomation(string? Service):IQuery<DemoReply>;
public sealed class ReadAutomationHandler(AutomationStore store,ICallerContextAccessor caller):IQueryHandler<ReadAutomation,DemoReply>
{
    public ValueTask<DemoReply> HandleAsync(ReadAutomation query,CancellationToken ct)=>new(store.Catalogue((DemoActor)caller.Current,query.Service));
}
[Access(Callers=CallerKinds.User)]
public sealed record PublishRecipeEvidence(string Recipe,int ExpectedVersion,string? ArticleId,int? ArticleRevision,string? Rationale):ICommand<DemoReply>;
public sealed class PublishRecipeEvidenceHandler(AutomationStore store,ICallerContextAccessor caller):ICommandHandler<PublishRecipeEvidence,DemoReply>
{
    public ValueTask<DemoReply> HandleAsync(PublishRecipeEvidence command,CancellationToken ct)=>new(store.Bind((DemoActor)caller.Current,command));
}
[Access(Callers=CallerKinds.User)]
public sealed record RunModelEvaluation(string? Id,string? Service):ICommand<DemoReply>;
public sealed class RunModelEvaluationHandler(AutomationStore store,ICallerContextAccessor caller):ICommandHandler<RunModelEvaluation,DemoReply>
{
    public ValueTask<DemoReply> HandleAsync(RunModelEvaluation command,CancellationToken ct)=>new(store.RunEvaluation((DemoActor)caller.Current,command));
}
[Access(Callers=CallerKinds.User)]
public sealed record ReadModelEvaluation(string Id):IQuery<DemoReply>;
public sealed class ReadModelEvaluationHandler(AutomationStore store,ICallerContextAccessor caller):IQueryHandler<ReadModelEvaluation,DemoReply>
{
    public ValueTask<DemoReply> HandleAsync(ReadModelEvaluation query,CancellationToken ct)=>new(store.ReadEvaluation((DemoActor)caller.Current,query.Id));
}
[Access(Callers=CallerKinds.User)]
public sealed record DecideModelDeployment(string Id,int ExpectedVersion,bool Enable,string? Rationale):ICommand<DemoReply>;
public sealed class DecideModelDeploymentHandler(AutomationStore store,ICallerContextAccessor caller):ICommandHandler<DecideModelDeployment,DemoReply>
{
    public ValueTask<DemoReply> HandleAsync(DecideModelDeployment command,CancellationToken ct)=>new(store.DecideDeployment((DemoActor)caller.Current,command));
}
[Access(Callers=CallerKinds.User)]
public sealed record ProposeAutomation(string? Id,string? IncidentId,int ExpectedIncidentRevision):ICommand<DemoReply>;
public sealed class ProposeAutomationHandler(AutomationStore store,ICallerContextAccessor caller):ICommandHandler<ProposeAutomation,DemoReply>
{
    public ValueTask<DemoReply> HandleAsync(ProposeAutomation command,CancellationToken ct)=>new(store.Generate((DemoActor)caller.Current,command));
}
[Access(Callers=CallerKinds.User)]
public sealed record ReadAutomationProposal(string Id):IQuery<DemoReply>;
public sealed class ReadAutomationProposalHandler(AutomationStore store,ICallerContextAccessor caller):IQueryHandler<ReadAutomationProposal,DemoReply>
{
    public ValueTask<DemoReply> HandleAsync(ReadAutomationProposal query,CancellationToken ct)=>new(store.ReadProposal((DemoActor)caller.Current,query.Id));
}
[Access(Callers=CallerKinds.User)]
public sealed record ReadQualification(string? Service):IQuery<DemoReply>;
public sealed class ReadQualificationHandler(QualificationStore store,ICallerContextAccessor caller):IQueryHandler<ReadQualification,DemoReply>
{
    public ValueTask<DemoReply> HandleAsync(ReadQualification query,CancellationToken ct)=>new(store.Read((DemoActor)caller.Current,query.Service));
}
[Access(Callers=CallerKinds.User)]
public sealed record ReadPilotQualification:IQuery<DemoReply>;
public sealed class ReadPilotQualificationHandler(PilotQualificationStore store,ICallerContextAccessor caller):IQueryHandler<ReadPilotQualification,DemoReply>
{
    public ValueTask<DemoReply> HandleAsync(ReadPilotQualification query,CancellationToken ct)=>new(store.Read((DemoActor)caller.Current));
}
[Access(Callers=CallerKinds.User)]
public sealed record RecordPilotEvidence(string Gate,int ExpectedVersion,string? Reference,string? Digest,string? Outcome,long ObservedAt,string? Summary):ICommand<DemoReply>;
public sealed class RecordPilotEvidenceHandler(PilotQualificationStore store,ICallerContextAccessor caller):ICommandHandler<RecordPilotEvidence,DemoReply>
{
    public ValueTask<DemoReply> HandleAsync(RecordPilotEvidence command,CancellationToken ct)=>new(store.Record((DemoActor)caller.Current,command));
}
[Access(Callers=CallerKinds.User)]
public sealed record ReviewPilotEvidence(string Gate,int ExpectedVersion,string? Decision,string? Note):ICommand<DemoReply>;
public sealed class ReviewPilotEvidenceHandler(PilotQualificationStore store,ICallerContextAccessor caller):ICommandHandler<ReviewPilotEvidence,DemoReply>
{
    public ValueTask<DemoReply> HandleAsync(ReviewPilotEvidence command,CancellationToken ct)=>new(store.Review((DemoActor)caller.Current,command));
}
internal static class AutomationEndpoints
{
    internal static void MapAutomation(this RouteGroupBuilder api)
    {
        var group=api.MapGroup("/automation");
        group.MapGet("/catalogue",async(string? service,IDispatcher dispatcher,CancellationToken ct)=>ToHttp(await dispatcher.TrySendAsync(new ReadAutomation(service),ct)));
        group.MapPost("/recipes/{recipe}/evidence",async(string recipe,EvidenceInput input,IDispatcher dispatcher,CancellationToken ct)=>
            ToHttp(await dispatcher.TrySendAsync(new PublishRecipeEvidence(recipe,input.ExpectedVersion,input.ArticleId,input.ArticleRevision,input.Rationale),ct)));
        group.MapPost("/evaluations",async(RunModelEvaluation command,IDispatcher dispatcher,CancellationToken ct)=>ToHttp(await dispatcher.TrySendAsync(command,ct)));
        group.MapGet("/evaluations/{id}",async(string id,IDispatcher dispatcher,CancellationToken ct)=>ToHttp(await dispatcher.TrySendAsync(new ReadModelEvaluation(id),ct)));
        group.MapPost("/evaluations/{id}/deployment",async(string id,DeploymentInput input,IDispatcher dispatcher,CancellationToken ct)=>
            ToHttp(await dispatcher.TrySendAsync(new DecideModelDeployment(id,input.ExpectedVersion,input.Enable,input.Rationale),ct)));
        group.MapPost("/proposals",async(ProposeAutomation command,IDispatcher dispatcher,CancellationToken ct)=>ToHttp(await dispatcher.TrySendAsync(command,ct)));
        group.MapGet("/proposals/{id}",async(string id,IDispatcher dispatcher,CancellationToken ct)=>ToHttp(await dispatcher.TrySendAsync(new ReadAutomationProposal(id),ct)));
        group.MapGet("/qualification",async(string? service,IDispatcher dispatcher,CancellationToken ct)=>ToHttp(await dispatcher.TrySendAsync(new ReadQualification(service),ct)));
        group.MapGet("/pilot-qualification",async(IDispatcher dispatcher,CancellationToken ct)=>ToHttp(await dispatcher.TrySendAsync(new ReadPilotQualification(),ct)));
        group.MapPost("/pilot-qualification/evidence",async(RecordPilotEvidence command,IDispatcher dispatcher,CancellationToken ct)=>ToHttp(await dispatcher.TrySendAsync(command,ct)));
        group.MapPost("/pilot-qualification/reviews",async(ReviewPilotEvidence command,IDispatcher dispatcher,CancellationToken ct)=>ToHttp(await dispatcher.TrySendAsync(command,ct)));
    }
    private sealed record EvidenceInput(int ExpectedVersion,string? ArticleId,int? ArticleRevision,string? Rationale);
    private sealed record DeploymentInput(int ExpectedVersion,bool Enable,string? Rationale);
}
