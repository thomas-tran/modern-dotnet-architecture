using Sinew;

namespace ServiceMind.ServiceDesk.Equipment;

[Access(Callers = CallerKinds.User)]
public sealed record ListHeadsets : IQuery<DemoReply>;

public sealed class ListHeadsetsHandler(EquipmentStore store, ICallerContextAccessor caller)
    : IQueryHandler<ListHeadsets, DemoReply>
{
    public ValueTask<DemoReply> HandleAsync(ListHeadsets query, CancellationToken ct) =>
        new(store.List((DemoActor)caller.Current));
}

[Access(Callers = CallerKinds.User)]
public sealed record ReadHeadset(string Id) : IQuery<DemoReply>;

public sealed class ReadHeadsetHandler(EquipmentStore store, ICallerContextAccessor caller)
    : IQueryHandler<ReadHeadset, DemoReply>
{
    public ValueTask<DemoReply> HandleAsync(ReadHeadset query, CancellationToken ct) =>
        new(store.Read((DemoActor)caller.Current, query.Id));
}

[Access(Callers = CallerKinds.User)]
public sealed record SubmitHeadset(string Id, string? Model) : ICommand<DemoReply>;

public sealed class SubmitHeadsetHandler(EquipmentStore store, ICallerContextAccessor caller)
    : ICommandHandler<SubmitHeadset, DemoReply>
{
    public ValueTask<DemoReply> HandleAsync(SubmitHeadset command, CancellationToken ct) =>
        new(store.Submit((DemoActor)caller.Current, command));
}

[Access(Callers = CallerKinds.User)]
public sealed record ReviseHeadset(string Id, int ExpectedRevision, string? Model) : ICommand<DemoReply>;

public sealed class ReviseHeadsetHandler(EquipmentStore store, ICallerContextAccessor caller)
    : ICommandHandler<ReviseHeadset, DemoReply>
{
    public ValueTask<DemoReply> HandleAsync(ReviseHeadset command, CancellationToken ct) =>
        new(store.Revise((DemoActor)caller.Current, command));
}

[Access(Callers = CallerKinds.User)]
public sealed record DecideHeadset(string Id, int ExpectedRevision, string? Outcome, string RetryKey) : ICommand<DemoReply>;

public sealed class DecideHeadsetHandler(EquipmentStore store, ICallerContextAccessor caller)
    : ICommandHandler<DecideHeadset, DemoReply>
{
    public ValueTask<DemoReply> HandleAsync(DecideHeadset command, CancellationToken ct) =>
        new(store.Decide((DemoActor)caller.Current, command));
}

[Access(Callers = CallerKinds.User)]
public sealed record DispatchHeadset(string Id, int ExpectedRevision, string? Reference) : ICommand<DemoReply>;

public sealed class DispatchHeadsetHandler(EquipmentStore store, ICallerContextAccessor caller)
    : ICommandHandler<DispatchHeadset, DemoReply>
{
    public ValueTask<DemoReply> HandleAsync(DispatchHeadset command, CancellationToken ct) =>
        new(store.RecordDispatch((DemoActor)caller.Current, command));
}

[Access(Callers = CallerKinds.User)]
public sealed record ReceiveHeadset(string Id, int ExpectedRevision) : ICommand<DemoReply>;

public sealed class ReceiveHeadsetHandler(EquipmentStore store, ICallerContextAccessor caller)
    : ICommandHandler<ReceiveHeadset, DemoReply>
{
    public ValueTask<DemoReply> HandleAsync(ReceiveHeadset command, CancellationToken ct) =>
        new(store.ConfirmReceipt((DemoActor)caller.Current, command));
}
