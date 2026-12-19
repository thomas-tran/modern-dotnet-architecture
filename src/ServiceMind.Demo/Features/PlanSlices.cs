using Sinew;

namespace ServiceMind.Demo;

[Access(Callers = CallerKinds.User)]
public sealed record SubmitPlan(string Id, string Ticket) : ICommand<DemoReply>;

public sealed class SubmitPlanHandler(DemoStore store, IntakeAnalysis analysis, ICallerContextAccessor caller)
    : ICommandHandler<SubmitPlan, DemoReply>
{
    public async ValueTask<DemoReply> HandleAsync(SubmitPlan command, CancellationToken ct)
    {
        var actor = (DemoActor)caller.Current;
        if (!actor.IsEmployee) return DemoReply.Reject(403, "Sign in as an employee or contractor to submit a plan.");
        if (!RequestId.IsValid(command.Id) || string.IsNullOrWhiteSpace(command.Ticket) || command.Ticket.Length > 1000)
            return DemoReply.Reject(400, "Enter a plan identifier and a ticket of at most 1,000 characters.");
        var candidate = await analysis.Suggest(command.Ticket, ct);
        return store.Submit(actor, command, candidate);
    }
}

[Access(Callers = CallerKinds.User | CallerKinds.Agent)]
public sealed record ReadPlan(string Id) : IQuery<DemoReply>;

public sealed class ReadPlanHandler(DemoStore store, ICallerContextAccessor caller) : IQueryHandler<ReadPlan, DemoReply>
{
    public ValueTask<DemoReply> HandleAsync(ReadPlan query, CancellationToken ct) =>
        new(store.Read((DemoActor)caller.Current, query.Id));
}

[Access(Callers = CallerKinds.User)]
public sealed record ConfirmPlan(string Id, int ExpectedRevision, int Days, bool ReuseDatabase) : ICommand<DemoReply>;

public sealed class ConfirmPlanHandler(DemoStore store, ICallerContextAccessor caller)
    : ICommandHandler<ConfirmPlan, DemoReply>
{
    public ValueTask<DemoReply> HandleAsync(ConfirmPlan command, CancellationToken ct) =>
        new(store.Confirm((DemoActor)caller.Current, command));
}

[Access(Callers = CallerKinds.User)]
public sealed record ApprovePlan(string Id, int ExpectedRevision, string RetryKey) : ICommand<DemoReply>;

public sealed class ApprovePlanHandler(DemoStore store, ICallerContextAccessor caller)
    : ICommandHandler<ApprovePlan, DemoReply>
{
    public ValueTask<DemoReply> HandleAsync(ApprovePlan command, CancellationToken ct) =>
        new(store.Approve((DemoActor)caller.Current, command));
}

[Access(Callers = CallerKinds.User)]
public sealed record CancelPlan(string Id, int ExpectedRevision) : ICommand<DemoReply>;

public sealed class CancelPlanHandler(DemoStore store, ICallerContextAccessor caller)
    : ICommandHandler<CancelPlan, DemoReply>
{
    public ValueTask<DemoReply> HandleAsync(CancelPlan command, CancellationToken ct) =>
        new(store.Cancel((DemoActor)caller.Current, command));
}
