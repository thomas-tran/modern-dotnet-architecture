using ServiceMind.Fulfilment;
using ServiceMind.Fulfilment.Contracts;
using ServiceMind.Requests;
using Sinew;

namespace ServiceMind.Demo;

/// <summary>
/// The onboarding workspace's plan routes, composed from the modules. Requests decides every request operation, who may
/// see a case and the case state, ready and blocked included; Fulfilment reports the tasks and their activity through
/// its reader; the host adds the history it still keeps and shapes the views the React workspace and the acceptance
/// scripts read. A refusal carries the module's sentence as <c>reason</c> and its stable code as <c>code</c>.
/// </summary>
internal sealed class PlanViews(RequestsOperations requests, IFulfilmentReader fulfilment, DemoStore store,
    IntakeAnalysis analysis, ICallerContextAccessor callers)
{
    /// <summary>The one agent the workspace delegates to.</summary>
    public const string Agent = "assistant";

    private DemoActor Actor => (DemoActor)callers.Current;

    public async Task<DemoReply> ListAsync(CancellationToken ct)
    {
        if (Actor.Kind != CallerKind.User) return DemoReply.Ok(Array.Empty<object>());
        var reply = await requests.ListAsync(null, ct);
        return reply.Succeeded
            ? DemoReply.Ok(reply.Cases.Select(item => new
            {
                id = item.Id, owner = item.Requester, state = State(item.State), revision = item.Revision
            }).ToArray())
            : Refused(reply);
    }

    public async Task<DemoReply> SubmitAsync(IntakeInput input, CancellationToken ct)
    {
        if (!Actor.IsEmployee) return DemoReply.Reject(403, "Sign in as an employee or contractor to submit a plan.");
        // Only a valid intake reaches the intake analysis; Requests refuses the rest with its own reason.
        RequestCandidate? candidate = null;
        if (RequestId.IsValid(input.Id) && !string.IsNullOrWhiteSpace(input.Ticket) && input.Ticket.Length <= 1000)
        {
            var suggested = await analysis.Suggest(input.Ticket, ct);
            candidate = new RequestCandidate(suggested.Days, suggested.Source, suggested.Explanation);
        }

        return await ChangedAsync(await requests.SubmitAsync(input.Id, input.Ticket, candidate, ct), ct);
    }

    public async Task<DemoReply> ReadAsync(string id, bool progressOnly, CancellationToken ct)
    {
        var reply = await requests.ReadAsync(id, Agent, ct);
        return reply.Succeeded
            ? await ViewAsync(reply.Case!, 200, progressOnly || Actor.Kind == CallerKind.Agent, ct)
            : Refused(reply);
    }

    public async Task<DemoReply> ConfirmAsync(string id, TermsInput input, CancellationToken ct) =>
        await ChangedAsync(await requests.ConfirmTermsAsync(id, input.ExpectedRevision, input.Days,
            input.ReuseDatabase, ct), ct);

    public async Task<DemoReply> ApproveAsync(string id, int expectedRevision, string? retryKey, CancellationToken ct)
    {
        var reply = await requests.ApproveAsync(id, expectedRevision, string.IsNullOrEmpty(retryKey) ? null : retryKey, ct);
        if (!reply.Succeeded) return Refused(reply);
        var decided = reply.Case!;
        return DemoReply.Ok(new
        {
            id = decided.Id, revision = decided.Revision, decisionId = decided.DecisionId,
            approvedAt = decided.DecidedAt?.ToUnixTimeSeconds()
        });
    }

    public async Task<DemoReply> CancelAsync(string id, int expectedRevision, CancellationToken ct) =>
        await ChangedAsync(await requests.CancelAsync(id, expectedRevision, ct), ct);

    public async Task<DemoReply> GrantAsync(string id, bool enabled, CancellationToken ct)
    {
        var reply = await requests.SetDelegationAsync(id, Agent, enabled, ct);
        return reply.Succeeded
            ? DemoReply.Ok(new { enabled, durationMinutes = (int)reply.DelegationLifetime!.Value.TotalMinutes })
            : Refused(reply);
    }

    public async Task<DemoReply> RecordTrainingAsync(string id, CancellationToken ct) =>
        await ChangedAsync(await requests.RecordTrainingAsync(id, ct), ct);

    public async Task<DemoReply> ChallengeAsync(string id, CancellationToken ct)
    {
        var reply = await requests.CreateChallengeAsync(id, ct);
        return reply.Succeeded
            ? DemoReply.Created(new
            {
                nonce = reply.Challenge!.Nonce, revision = reply.Challenge.Revision,
                expiresAt = reply.Challenge.ExpiresAt.ToUnixTimeSeconds()
            })
            : Refused(reply);
    }

    /// <summary>The demo profile's holder: signs a presentation for Daniel's open challenge with the lab issuer.</summary>
    public async Task<DemoReply> PresentAsync(string id, string nonce, CredentialLab credentials, CancellationToken ct)
    {
        var reply = await requests.FindChallengeAsync(id, nonce, ct);
        return reply is { Succeeded: true, Challenge: { } challenge } && Actor.UserId is { } subject
            ? DemoReply.Ok(new { presentation = credentials.Present(subject, challenge) })
            : DemoReply.Reject(409, "Request a fresh challenge as Daniel on the current plan.", reply.Reason);
    }

    public async Task<DemoReply> VerifyAsync(string id, EvidenceInput input, CancellationToken ct)
    {
        var reply = await requests.AcceptEvidenceAsync(id, input.Nonce, input.Presentation, ct);
        if (!reply.Succeeded) return Refused(reply);
        var evidence = reply.Evidence!;
        return DemoReply.Ok(new
        {
            id = evidence.Id, revision = evidence.Revision, verified = true, course = evidence.Course,
            disclosed = evidence.Disclosed, expiresAt = evidence.ExpiresAt.ToUnixTimeSeconds()
        });
    }

    public async Task<IResult> LedgerAsync(string id, IMessageLedger ledger, ProviderSimulator? simulator,
        CancellationToken ct)
    {
        if (!Actor.IsOperator) return Results.StatusCode(403);
        var reply = await requests.ReadAsync(id, null, ct);
        if (!reply.Succeeded) return Refused(reply).ToHttp();
        var read = reply.Case!;
        var job = await fulfilment.ReadJobAsync(read.Tenant, read.Id, ct);
        return Results.Ok(new
        {
            caseLedger = new
            {
                id = read.Id, state = State(read.State), decision = read.DecisionId,
                tasks = job?.Tasks ?? [], outbox = ledger.Read(read.Tenant, read.Id),
                outcomes = await requests.ReadResourceOutcomesAsync(read.Id, ct)
            },
            provider = simulator?.ListEffects(read.Tenant, read.Id)
        });
    }

    public async Task<DemoReply> ExpireDatabaseAsync(string id, FulfilmentOperations operations, CancellationToken ct)
    {
        if (!Actor.IsOperator) return DemoReply.Reject(403, "Only the demo operator can advance a database expiry.");
        return await operations.AdvanceDatabaseExpiryAsync(Actor.Tenant, id, ct)
            ? DemoReply.Ok(new { due = true })
            : DemoReply.Reject(409, "This plan has no active database created by the provider simulator.");
    }

    // A change answers with the plan as the caller now sees it, including the assistant grant a read reports. A caller
    // who may change a case but not read it, such as a workload training verifier, gets the changed case itself.
    private async Task<DemoReply> ChangedAsync(RequestsReply reply, CancellationToken ct)
    {
        if (!reply.Succeeded) return Refused(reply);
        var current = reply.Case!;
        if (Actor.Kind == CallerKind.User && await requests.ReadAsync(current.Id, Agent, ct) is { Succeeded: true, Case: { } read })
            current = read;
        return await ViewAsync(current, reply.Status, progressOnly: false, ct);
    }

    private async Task<DemoReply> ViewAsync(RequestSnapshot read, int status, bool progressOnly, CancellationToken ct)
    {
        var job = read.DecisionId is null ? null : await fulfilment.ReadJobAsync(read.Tenant, read.Id, ct);
        IReadOnlyList<FulfilmentActivity> activity = read.DecisionId is null || progressOnly
            ? []
            : await fulfilment.ReadActivityAsync(read.Tenant, read.Id, ct);
        IReadOnlyList<FulfilmentTask> tasks = job?.Tasks ?? [];
        var progress = Progress(read, job);
        if (progressOnly)
            return new DemoReply(status, new
            {
                id = read.Id, state = State(read.State), revision = read.Revision, progress,
                tasks = tasks.Select(task => new { kind = task.Kind, state = Visible(read, task) })
            });

        return new DemoReply(status, new
        {
            id = read.Id, owner = read.Requester, ticket = read.Ticket, state = State(read.State),
            revision = read.Revision, days = read.Days, reuseDatabase = read.ReuseDatabase, decision = read.DecisionId,
            contractor = read.Contractor, trainingCurrent = read.TrainingCurrent, assistantGrant = read.AgentGrant,
            candidate = read.Candidate is { } candidate
                ? new Candidate(candidate.Days, candidate.Source, candidate.Explanation)
                : null,
            progress,
            tasks = tasks.Select(task => new
            {
                kind = task.Kind, operation = task.OperationId, state = Visible(read, task),
                reference = task.Reference, attributable = task.Attributable, detail = task.Detail
            }),
            timeline = store.Timeline(read.Tenant, read.Id),
            activity = activity.Select(item => new
            {
                kind = item.Activity, detail = item.Detail, time = item.OccurredAt.ToUnixTimeSeconds()
            }),
            notifications = store.Notifications(read.Tenant, read.Id)
        });
    }

    /// <summary>The workspace calls a case awaiting terms a draft; the other Requests states keep their names.</summary>
    internal static string State(string state) => state == "awaiting-terms" ? "draft" : state;

    /// <summary>A task held for training shows as waiting until the evidence is current, then as queued.</summary>
    internal static string Visible(RequestSnapshot read, FulfilmentTask task) =>
        task.State is "queued" or "waiting-training" && task.NeedsTraining
            ? read.TrainingCurrent ? "queued" : "waiting-training"
            : task.State;

    /// <summary>
    /// One word for the plan, from the case state in Requests and the task states in Fulfilment. A plan is complete only
    /// when Requests has accepted readiness; until then every task can be ready while the plan awaits confirmation. A
    /// cancelled plan is settled once no task is still with the provider and no created resource is left to release.
    /// </summary>
    internal static string Progress(RequestSnapshot read, FulfilmentJob? job)
    {
        IReadOnlyList<FulfilmentTask> tasks = job?.Tasks ?? [];
        if (read.State == "cancelled")
            return read.DecisionId is not null && (job is not { Cancelled: true }
                || tasks.Any(task => task.State is "running" or "uncertain" or "release-pending"
                    || task is { State: "ready", Attributable: true, Kind: not "training" }))
                ? "cancelled-cleanup-pending"
                : "cancelled-settled";
        if (read.State is not ("approved" or "ready")) return State(read.State);
        if (tasks.Count == 0) return "awaiting-fulfilment";
        var states = tasks.Select(task => Visible(read, task)).ToArray();
        if (states.All(state => state == "ready")) return read.State == "ready" ? "complete" : "awaiting-confirmation";
        if (states.Contains("uncertain")) return "reconciling";
        if (states.Contains("waiting-training")) return "waiting-training";
        if (states.Any(state => state is "released" or "cancelled" or "needs-attention")) return "needs-attention";
        return states.Contains("ready") ? "partial" : "awaiting-fulfilment";
    }

    private static DemoReply Refused(RequestsReply reply) => DemoReply.Reject(reply.Status,
        reply.Detail ?? reply.Status switch
        {
            404 => "The plan is unavailable to this caller.",
            403 => "This caller may not perform that operation.",
            _ => "The operation did not complete."
        }, reply.Reason);
}
