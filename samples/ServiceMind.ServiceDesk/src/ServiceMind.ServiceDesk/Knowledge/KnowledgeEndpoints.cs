using Sinew;
using static ServiceMind.ServiceDesk.DispatchHttp;

namespace ServiceMind.ServiceDesk.Knowledge;

internal static class KnowledgeEndpoints
{
    internal static void MapKnowledge(this RouteGroupBuilder api)
    {
        var knowledge = api.MapGroup("/knowledge");
        knowledge.MapGet("/search", async (string? service, string? q, IDispatcher dispatcher, CancellationToken ct) =>
            ToHttp(await dispatcher.TrySendAsync(new LookupKnowledge(service, q), ct)));
        knowledge.MapGet("/articles/{id}/revisions/{revision:int}", async (string id, int revision, IDispatcher dispatcher, CancellationToken ct) =>
            ToHttp(await dispatcher.TrySendAsync(new LookupKnowledge(null, null, id, revision), ct)));
        knowledge.MapGet("/articles", async (IDispatcher dispatcher, CancellationToken ct) =>
            ToHttp(await dispatcher.TrySendAsync(new ListArticleRevisions(), ct)));
        knowledge.MapPost("/articles", async (DraftArticle body, IDispatcher dispatcher, CancellationToken ct) =>
            ToHttp(await dispatcher.TrySendAsync(body, ct)));
        knowledge.MapPost("/articles/{id}/revisions/{revision:int}/publication", async (string id, int revision,
            IDispatcher dispatcher, CancellationToken ct) =>
            ToHttp(await dispatcher.TrySendAsync(new ChangeArticlePublication(id, revision, Withdraw: false), ct)));
        knowledge.MapDelete("/articles/{id}/revisions/{revision:int}/publication", async (string id, int revision,
            IDispatcher dispatcher, CancellationToken ct) =>
            ToHttp(await dispatcher.TrySendAsync(new ChangeArticlePublication(id, revision, Withdraw: true), ct)));

        var copilot = api.MapGroup("/desk/incidents/{incidentId}/copilot");
        copilot.MapPost("", async (string incidentId, CopilotInput body, IDispatcher dispatcher, CancellationToken ct) =>
            ToHttp(await dispatcher.TrySendAsync(new SuggestCopilot(incidentId, body.ExpectedRevision, body.Audience), ct)));
        copilot.MapGet("/{draftId}", async (string incidentId, string draftId, IDispatcher dispatcher, CancellationToken ct) =>
            ToHttp(await dispatcher.TrySendAsync(new ReadCopilot(incidentId, draftId), ct)));
    }

    private sealed record CopilotInput(int ExpectedRevision, string? Audience);
}

[Access(Callers = CallerKinds.User)]
public sealed record LookupKnowledge(string? Service, string? Query, string? ArticleId = null, int Revision = 0) : IQuery<DemoReply>;
public sealed class LookupKnowledgeHandler(KnowledgeStore store, ICallerContextAccessor caller)
    : IQueryHandler<LookupKnowledge, DemoReply>
{
    public ValueTask<DemoReply> HandleAsync(LookupKnowledge query, CancellationToken ct) =>
        new(query.ArticleId is { } id ? store.Read((DemoActor)caller.Current, id, query.Revision)
            : store.Search((DemoActor)caller.Current, query.Service, query.Query));
}

[Access(Callers = CallerKinds.User)]
public sealed record ListArticleRevisions : IQuery<DemoReply>;
public sealed class ListArticleRevisionsHandler(KnowledgeStore store, ICallerContextAccessor caller)
    : IQueryHandler<ListArticleRevisions, DemoReply>
{
    public ValueTask<DemoReply> HandleAsync(ListArticleRevisions query, CancellationToken ct) =>
        new(store.Manage((DemoActor)caller.Current));
}

[Access(Callers = CallerKinds.User)]
public sealed record DraftArticle(string Id, int ExpectedRevision, string? Service, string? Audience, string? Title, string? Guidance)
    : ICommand<DemoReply>;
public sealed class DraftArticleHandler(KnowledgeStore store, ICallerContextAccessor caller)
    : ICommandHandler<DraftArticle, DemoReply>
{
    public ValueTask<DemoReply> HandleAsync(DraftArticle command, CancellationToken ct) =>
        new(store.Draft((DemoActor)caller.Current, command));
}

[Access(Callers = CallerKinds.User)]
public sealed record ChangeArticlePublication(string Id, int Revision, bool Withdraw) : ICommand<DemoReply>;
public sealed class ChangeArticlePublicationHandler(KnowledgeStore store, ICallerContextAccessor caller)
    : ICommandHandler<ChangeArticlePublication, DemoReply>
{
    public ValueTask<DemoReply> HandleAsync(ChangeArticlePublication command, CancellationToken ct) =>
        new(store.ChangePublication((DemoActor)caller.Current, command));
}

[Access(Callers = CallerKinds.User)]
public sealed record SuggestCopilot(string IncidentId, int ExpectedRevision, string? Audience) : ICommand<DemoReply>;
public sealed class SuggestCopilotHandler(AnalystCopilot copilot, ICallerContextAccessor caller)
    : ICommandHandler<SuggestCopilot, DemoReply>
{
    public async ValueTask<DemoReply> HandleAsync(SuggestCopilot command, CancellationToken ct) =>
        await copilot.Suggest((DemoActor)caller.Current, command, ct);
}

[Access(Callers = CallerKinds.User)]
public sealed record ReadCopilot(string IncidentId, string DraftId) : IQuery<DemoReply>;
public sealed class ReadCopilotHandler(AnalystCopilot copilot, ICallerContextAccessor caller)
    : IQueryHandler<ReadCopilot, DemoReply>
{
    public ValueTask<DemoReply> HandleAsync(ReadCopilot query, CancellationToken ct) =>
        new(copilot.Read((DemoActor)caller.Current, query));
}
