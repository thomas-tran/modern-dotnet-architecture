using Sinew;

namespace ServiceMind.ServiceDesk.Desk;

[Access(Callers = CallerKinds.User)]
public sealed record ReportIncident(string Id, string? Service, string? Impact, string? Symptoms) : ICommand<DemoReply>;

public sealed class ReportIncidentHandler(IncidentStore store, ICallerContextAccessor caller)
    : ICommandHandler<ReportIncident, DemoReply>
{
    public ValueTask<DemoReply> HandleAsync(ReportIncident command, CancellationToken ct) =>
        new(store.Report((DemoActor)caller.Current, command));
}

[Access(Callers = CallerKinds.User)]
public sealed record ReadIncidents(string? Id = null) : IQuery<DemoReply>;

public sealed class ReadIncidentsHandler(IncidentStore store, ICallerContextAccessor caller)
    : IQueryHandler<ReadIncidents, DemoReply>
{
    public ValueTask<DemoReply> HandleAsync(ReadIncidents query, CancellationToken ct) =>
        new(store.Read((DemoActor)caller.Current, query.Id));
}

[Access(Callers = CallerKinds.User)]
public sealed record ActOnIncident(string Id, int ExpectedRevision, string? Action, string? Note, string? Queue)
    : ICommand<DemoReply>;

public sealed class ActOnIncidentHandler(IncidentStore store, ICallerContextAccessor caller)
    : ICommandHandler<ActOnIncident, DemoReply>
{
    public ValueTask<DemoReply> HandleAsync(ActOnIncident command, CancellationToken ct) =>
        new(store.Act((DemoActor)caller.Current, command));
}

[Access(Callers = CallerKinds.User)]
public sealed record ReadOnCallAlerts : IQuery<DemoReply>;

public sealed class ReadOnCallAlertsHandler(IncidentStore store, ICallerContextAccessor caller)
    : IQueryHandler<ReadOnCallAlerts, DemoReply>
{
    public ValueTask<DemoReply> HandleAsync(ReadOnCallAlerts query, CancellationToken ct) =>
        new(store.Alerts((DemoActor)caller.Current));
}

[Access(Callers = CallerKinds.User)]
public sealed record ReadPayrollUpdates : IQuery<DemoReply>;

public sealed class ReadPayrollUpdatesHandler(PayrollStatusStore store, ICallerContextAccessor caller)
    : IQueryHandler<ReadPayrollUpdates, DemoReply>
{
    public ValueTask<DemoReply> HandleAsync(ReadPayrollUpdates query, CancellationToken ct) =>
        new(store.Updates((DemoActor)caller.Current));
}

[Access(Callers = CallerKinds.User)]
public sealed record DraftPayrollUpdate(string Id, string? Status, string? Message) : ICommand<DemoReply>;

public sealed class DraftPayrollUpdateHandler(PayrollStatusStore store, ICallerContextAccessor caller)
    : ICommandHandler<DraftPayrollUpdate, DemoReply>
{
    public ValueTask<DemoReply> HandleAsync(DraftPayrollUpdate command, CancellationToken ct) =>
        new(store.Draft((DemoActor)caller.Current, command));
}

[Access(Callers = CallerKinds.User)]
public sealed record PublishPayrollUpdate(string Id, int ExpectedVersion) : ICommand<DemoReply>;

public sealed class PublishPayrollUpdateHandler(PayrollStatusStore store, ICallerContextAccessor caller)
    : ICommandHandler<PublishPayrollUpdate, DemoReply>
{
    public ValueTask<DemoReply> HandleAsync(PublishPayrollUpdate command, CancellationToken ct) =>
        new(store.Publish((DemoActor)caller.Current, command));
}

[Access(Callers = CallerKinds.User)]
public sealed record CheckPayrollStatus(string Id) : ICommand<DemoReply>;

public sealed class CheckPayrollStatusHandler(PayrollStatusStore store, ICallerContextAccessor caller)
    : ICommandHandler<CheckPayrollStatus, DemoReply>
{
    public ValueTask<DemoReply> HandleAsync(CheckPayrollStatus command, CancellationToken ct) =>
        new(store.Lookup((DemoActor)caller.Current, command.Id));
}
