using ServiceMind.Requests.Contracts;
using ServiceMind.Requests.Domain;
using ServiceMind.Requests.Persistence;
using Sinew;
using Sinew.Messaging;

namespace ServiceMind.Requests.Features;

/// <summary>
/// Priya approves revision <paramref name="ExpectedRevision"/>. <paramref name="RetryKey"/> is the optional
/// Idempotency-Key: with it, a retry after a lost reply returns the original decision instead of a conflict.
/// </summary>
[Access(Policy = RequestsAccess.ReviewPolicy, Callers = CallerKinds.User)]
internal sealed record ApproveRequest(string Id, int ExpectedRevision, string? RetryKey = null)
    : ICommand<RequestOutcome>;

internal sealed class ApproveRequestHandler(
    IRequestsStore store,
    RequestsOutbox outbox,
    ICallerContextAccessor callers,
    TimeProvider time,
    RequestsOptions options)
    : ICommandHandler<ApproveRequest, RequestOutcome>
{
    public async ValueTask<RequestOutcome> HandleAsync(ApproveRequest command, CancellationToken ct)
    {
        var caller = callers.Current;
        if (caller is not { Tenant: { } tenant } || (caller.UserId ?? caller.ServiceId) is not { } reviewerId)
            return RequestOutcome.Hidden;
        if (command.RetryKey is { } key && !ApprovalReceipts.IsValidKey(key))
            return new RequestOutcome.Invalid(RequestCodes.InvalidRetryKey);

        var fingerprint = ApprovalReceipts.Fingerprint(command.Id, command.ExpectedRevision);
        var now = time.GetUtcNow();
        await using var uow = await store.BeginAsync(ct);
        var current = await uow.FindAsync(tenant, command.Id, ct);
        var assigned = await uow.HoldReviewerGrantAsync(tenant, reviewerId, ct);
        var reviewer = new Reviewer(tenant, reviewerId, caller.Kind == CallerKind.User, assigned);

        // Access first, then the receipt, then the state guard: a retry of a committed approval must find its receipt
        // even though the case is no longer pending.
        if (current is null || !ApprovalPolicy.CanSee(reviewer, current.Review))
            return RequestOutcome.Hidden;
        if (command.RetryKey is { } retryKey
            && await uow.FindReceiptAsync(tenant, reviewerId, retryKey, now, ct) is { } receipt)
            return await RecoverAsync(uow, receipt, fingerprint, tenant, command.Id, ct);

        switch (ApprovalPolicy.Decide(reviewer, current.Review, command.ExpectedRevision))
        {
            case Verdict.Hidden:
                return RequestOutcome.Hidden;
            case Verdict.Forbidden:
                return new RequestOutcome.Forbidden(reviewer.Human
                    ? RequestCodes.SelfApproval
                    : RequestCodes.HumanReviewerRequired);
            case Verdict.Refresh:
                return RequestOutcome.Stale;
        }

        if (!await uow.TryApproveAsync(tenant, command.Id, command.ExpectedRevision, ct))
            return await AfterConflictAsync(uow, command, tenant, reviewerId, fingerprint, now, ct);

        var decision = new Decision(tenant, command.Id, command.ExpectedRevision, NewId(), reviewerId, NewId(), now);
        await uow.InsertDecisionAsync(decision, ct);

        var staging = new StageOptions { Tenant = tenant, CorrelationId = command.Id, CausationId = decision.DecisionId };
        await outbox.StageAsync(uow.Messages,
            new FulfilRequestV1(command.Id, decision.Revision, decision.OperationId, CatalogueTerms.Service,
                current.Days!.Value),
            staging, ct);
        await outbox.StageAsync(uow.Messages,
            new RequestApprovedV1(command.Id, decision.Revision, decision.DecisionId, decision.DecidedAt),
            staging, ct);

        if (command.RetryKey is { } newKey
            && !await uow.TryRecordReceiptAsync(new ApprovalReceipt(tenant, reviewerId, newKey, fingerprint,
                command.Id, decision.DecisionId, now, now + options.ReceiptRetention), ct))
            return await AfterConflictAsync(uow, command, tenant, reviewerId, fingerprint, now, ct);

        await uow.CommitAsync(ct);
        return RequestOutcome.Ok(current with
        {
            State = CaseStates.Approved,
            DecisionId = decision.DecisionId,
            OperationId = decision.OperationId,
            DecidedAt = decision.DecidedAt
        });
    }

    // A competing attempt committed first. With a retry key, its receipt may be this caller's original result.
    // PostgreSQL reads committed rows per statement, so the lookups below see what the competitor saved.
    private static async ValueTask<RequestOutcome> AfterConflictAsync(IRequestsUnitOfWork uow, ApproveRequest command,
        string tenant, string reviewerId, string fingerprint, DateTimeOffset now, CancellationToken ct) =>
        command.RetryKey is { } retryKey && await uow.FindReceiptAsync(tenant, reviewerId, retryKey, now, ct) is { } receipt
            ? await RecoverAsync(uow, receipt, fingerprint, tenant, command.Id, ct)
            : RequestOutcome.Stale;

    // The same validated input returns the original decision, as it was committed. Other input under the key conflicts.
    // The case is read again: the receipt may have committed after this transaction first read it.
    private static async ValueTask<RequestOutcome> RecoverAsync(IRequestsUnitOfWork uow, ApprovalReceipt receipt,
        string fingerprint, string tenant, string id, CancellationToken ct) =>
        ApprovalReceipts.Compare(receipt, fingerprint) == ReceiptVerdict.Replay
        && await uow.FindAsync(tenant, id, ct) is { } current && current.DecisionId == receipt.DecisionId
            ? RequestOutcome.Ok(current with { State = CaseStates.Approved })
            : new RequestOutcome.Conflict(RequestCodes.RetryKeyReused);

    private static string NewId() => Guid.NewGuid().ToString("N");
}
