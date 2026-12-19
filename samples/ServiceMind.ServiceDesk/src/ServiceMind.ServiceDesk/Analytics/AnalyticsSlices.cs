using Sinew;

namespace ServiceMind.ServiceDesk.Analytics;

[Access(Callers=CallerKinds.User)]
public sealed record ReadSlaPolicies(string? Service) : IQuery<DemoReply>;
public sealed class ReadSlaPoliciesHandler(SlaStore store,ICallerContextAccessor caller) : IQueryHandler<ReadSlaPolicies,DemoReply>
{
    public ValueTask<DemoReply> HandleAsync(ReadSlaPolicies query,CancellationToken ct)=>new(store.Policies((DemoActor)caller.Current,query.Service));
}
[Access(Callers=CallerKinds.User)]
public sealed record PublishSlaPolicy(string? Service,string? Priority,int ExpectedVersion,long ResponseSeconds,long ResolutionSeconds,string? Rationale,int? CalendarVersion=null) : ICommand<DemoReply>;
public sealed class PublishSlaPolicyHandler(SlaStore store,ICallerContextAccessor caller) : ICommandHandler<PublishSlaPolicy,DemoReply>
{
    public ValueTask<DemoReply> HandleAsync(PublishSlaPolicy command,CancellationToken ct)=>new(store.Publish((DemoActor)caller.Current,command));
}
[Access(Callers=CallerKinds.User)]
public sealed record ReadIncidentSla(string Id) : IQuery<DemoReply>;
public sealed class ReadIncidentSlaHandler(SlaStore store,ICallerContextAccessor caller) : IQueryHandler<ReadIncidentSla,DemoReply>
{
    public ValueTask<DemoReply> HandleAsync(ReadIncidentSla query,CancellationToken ct)=>new(store.ReadIncident((DemoActor)caller.Current,query.Id));
}
[Access(Callers=CallerKinds.User)]
public sealed record ReadAnalytics(string? Scope,string? Service,int Days) : IQuery<DemoReply>;
public sealed class ReadAnalyticsHandler(AnalyticsStore store,ICallerContextAccessor caller) : IQueryHandler<ReadAnalytics,DemoReply>
{
    public ValueTask<DemoReply> HandleAsync(ReadAnalytics query,CancellationToken ct)=>new(store.Dashboard((DemoActor)caller.Current,query));
}
[Access(Callers=CallerKinds.User)]
public sealed record ReadPredictiveInsights(string? Scope,string? Service,int Days) : IQuery<DemoReply>;
public sealed class ReadPredictiveInsightsHandler(PredictiveStore store,ICallerContextAccessor caller) : IQueryHandler<ReadPredictiveInsights,DemoReply>
{
    public ValueTask<DemoReply> HandleAsync(ReadPredictiveInsights query,CancellationToken ct)=>new(store.Read((DemoActor)caller.Current,query));
}
[Access(Callers=CallerKinds.User)]
public sealed record ReadCalendars(string? Service):IQuery<DemoReply>;
public sealed class ReadCalendarsHandler(CalendarStore store,ICallerContextAccessor caller):IQueryHandler<ReadCalendars,DemoReply>
{
    public ValueTask<DemoReply> HandleAsync(ReadCalendars query,CancellationToken ct)=>new(store.Read((DemoActor)caller.Current,query.Service));
}
[Access(Callers=CallerKinds.User)]
public sealed record PublishCalendar(string? Service,int ExpectedVersion,string? TimeZone,int[]? Weekdays,int StartMinute,int EndMinute,string[]? Holidays,string? Rationale):ICommand<DemoReply>;
public sealed class PublishCalendarHandler(CalendarStore store,ICallerContextAccessor caller):ICommandHandler<PublishCalendar,DemoReply>
{
    public ValueTask<DemoReply> HandleAsync(PublishCalendar command,CancellationToken ct)=>new(store.Publish((DemoActor)caller.Current,command));
}
[Access(Callers=CallerKinds.User)]
public sealed record PreviewCalendar(string? Service,int Version,long OpenedAt,long WorkingSeconds):IQuery<DemoReply>;
public sealed class PreviewCalendarHandler(CalendarStore store,ICallerContextAccessor caller):IQueryHandler<PreviewCalendar,DemoReply>
{
    public ValueTask<DemoReply> HandleAsync(PreviewCalendar query,CancellationToken ct)=>new(store.Preview((DemoActor)caller.Current,query));
}
