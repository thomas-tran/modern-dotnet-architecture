using System.Security.Cryptography;
using ServiceMind.Requests.Domain;
using ServiceMind.Requests.Persistence;
using Sinew;

namespace ServiceMind.Requests.Features;

/// <summary>Daniel asks for a challenge to answer with his training evidence, bound to his case's current revision.</summary>
[Access(Callers = CallerKinds.User)]
internal sealed record CreateEvidenceChallenge(string Id) : ICommand<RequestOutcome>;

internal sealed class CreateEvidenceChallengeHandler(IRequestsStore store, ICallerContextAccessor callers,
    TimeProvider time, RequestsOptions options)
    : ICommandHandler<CreateEvidenceChallenge, RequestOutcome>
{
    public async ValueTask<RequestOutcome> HandleAsync(CreateEvidenceChallenge command, CancellationToken ct)
    {
        if (callers.Current is not { Tenant: { } tenant, UserId: { } requester })
            return RequestOutcome.Hidden;

        await using var uow = await store.BeginAsync(ct);
        var current = await uow.FindAsync(tenant, command.Id, ct);
        switch (EvidenceRules.Challenge(requester, current))
        {
            case EvidenceVerdict.Hidden:
                return RequestOutcome.Hidden;
            case EvidenceVerdict.NotOpen:
                return new RequestOutcome.Conflict(RequestCodes.EvidenceNotOpen);
        }

        var challenge = new EvidenceChallenge(tenant, current!.Id, Convert.ToHexString(RandomNumberGenerator.GetBytes(24)),
            current.Revision, requester, time.GetUtcNow() + options.ChallengeLifetime);
        await uow.InsertChallengeAsync(challenge, ct);
        await uow.CommitAsync(ct);
        return new RequestOutcome.Challenged(challenge);
    }
}

/// <summary>Finds Daniel's open challenge, so a lab issuer can sign a presentation for it.</summary>
[Access(Callers = CallerKinds.User)]
internal sealed record FindEvidenceChallenge(string Id, string? Nonce) : IQuery<RequestOutcome>;

internal sealed class FindEvidenceChallengeHandler(IRequestsStore store, ICallerContextAccessor callers,
    TimeProvider time)
    : IQueryHandler<FindEvidenceChallenge, RequestOutcome>
{
    public async ValueTask<RequestOutcome> HandleAsync(FindEvidenceChallenge query, CancellationToken ct)
    {
        if (callers.Current is not { Tenant: { } tenant, UserId: { } requester })
            return RequestOutcome.Hidden;

        await using var uow = await store.BeginAsync(ct);
        var current = await uow.FindAsync(tenant, query.Id, ct);
        if (EvidenceRules.Challenge(requester, current) != EvidenceVerdict.Allowed || query.Nonce is not { Length: > 0 })
            return new RequestOutcome.Conflict(RequestCodes.ChallengeNotCurrent);
        return await uow.FindChallengeAsync(current!, query.Nonce, time.GetUtcNow(), ct) is { } challenge
            ? new RequestOutcome.Challenged(challenge)
            : new RequestOutcome.Conflict(RequestCodes.ChallengeNotCurrent);
    }
}

/// <summary>
/// Daniel answers his challenge with a presentation. The host's verifier checks the issuer, the nonce and the
/// disclosure policy; Requests then consumes the challenge and keeps the receipt with the case revision.
/// </summary>
[Access(Callers = CallerKinds.User)]
internal sealed record AcceptEvidence(string Id, string? Nonce, string? Presentation) : ICommand<RequestOutcome>;

internal sealed class AcceptEvidenceHandler(IRequestsStore store, ICallerContextAccessor callers, TimeProvider time,
    IEvidenceVerifier verifier)
    : ICommandHandler<AcceptEvidence, RequestOutcome>
{
    public const int MaximumPresentationLength = 16000;

    public async ValueTask<RequestOutcome> HandleAsync(AcceptEvidence command, CancellationToken ct)
    {
        if (callers.Current is not { Tenant: { } tenant, UserId: { } requester })
            return RequestOutcome.Hidden;
        if (command.Presentation is not { Length: > 0 and <= MaximumPresentationLength })
            return new RequestOutcome.Invalid(RequestCodes.InvalidPresentation);

        EvidenceChallenge? challenge;
        await using (var lookup = await store.BeginAsync(ct))
        {
            var current = await lookup.FindAsync(tenant, command.Id, ct);
            challenge = EvidenceRules.Challenge(requester, current) == EvidenceVerdict.Allowed && command.Nonce is { Length: > 0 }
                ? await lookup.FindChallengeAsync(current!, command.Nonce, time.GetUtcNow(), ct)
                : null;
        }

        if (challenge is null)
            return new RequestOutcome.Conflict(RequestCodes.ChallengeNotCurrent);

        // Verification can call out to an issuer, so it runs outside the write transaction.
        var assessment = await verifier.VerifyAsync(new EvidencePresentation(tenant, challenge.RequestId,
            challenge.Revision, requester, challenge.Nonce, challenge.ExpiresAt, command.Presentation), ct);
        if (!assessment.Accepted || assessment.Course is null)
            return new RequestOutcome.Unprocessable(RequestCodes.EvidenceRefused);

        await using var uow = await store.BeginAsync(ct);
        // Lock the case first, as the outcome consumer does, then read the clock: a time taken before waiting on the
        // lock cannot show that the challenge and the evidence are still current.
        var latest = await uow.LockAsync(tenant, command.Id, ct);
        var now = time.GetUtcNow();
        if (assessment.ExpiresAt <= now || latest is null || latest.Revision != challenge.Revision
            || EvidenceRules.Challenge(requester, latest) != EvidenceVerdict.Allowed
            || !await uow.TryConsumeChallengeAsync(tenant, challenge.Nonce, now, ct))
            return new RequestOutcome.Conflict(RequestCodes.ChallengeNotCurrent);

        await uow.RecordEvidenceAsync(new EvidenceReceipt(tenant, latest.Id, latest.Revision, requester,
            "verified presentation", now, assessment.ExpiresAt), ct);
        await uow.CommitAsync(ct);
        return new RequestOutcome.EvidenceRecorded(latest.Id, latest.Revision, assessment.Course, assessment.Disclosed,
            assessment.ExpiresAt);
    }
}

/// <summary>
/// Oliver, a training verifier, records that Maya completed the internal course for her approved case. The course
/// must already be assigned to her, which the host answers through <see cref="ITrainingAssignments"/>. A verifier may
/// also be a workload, such as a learning system's service identity holding the trainer role.
/// </summary>
[Access(Policy = RequestsAccess.TrainingPolicy, Callers = CallerKinds.User | CallerKinds.Workload)]
internal sealed record RecordTrainingCompletion(string Id) : ICommand<RequestOutcome>;

internal sealed class RecordTrainingCompletionHandler(IRequestsStore store, ICallerContextAccessor callers,
    TimeProvider time, RequestsOptions options, ITrainingAssignments assignments)
    : ICommandHandler<RecordTrainingCompletion, RequestOutcome>
{
    public async ValueTask<RequestOutcome> HandleAsync(RecordTrainingCompletion command, CancellationToken ct)
    {
        if (callers.Current is not { Tenant: { } tenant, UserId: { } verifier })
            return RequestOutcome.Hidden;

        var now = time.GetUtcNow();
        await using var uow = await store.BeginAsync(ct);
        var current = await uow.FindAsync(tenant, command.Id, ct);
        switch (EvidenceRules.InternalTraining(current))
        {
            case EvidenceVerdict.Hidden:
                return RequestOutcome.Hidden;
            case EvidenceVerdict.NotOpen:
                return new RequestOutcome.Conflict(RequestCodes.TrainingNotOpen);
        }

        if (!await assignments.IsAssignedAsync(tenant, current!.Id, ct))
            return new RequestOutcome.Conflict(RequestCodes.TrainingNotAssigned);
        if (!(await store.ReadStatusAsync(current, null, now, ct)).TrainingCurrent)
        {
            await uow.RecordEvidenceAsync(new EvidenceReceipt(tenant, current.Id, current.Revision, current.Requester,
                "internal completion recorded by " + verifier, now, now + options.InternalTrainingValidity), ct);
            await uow.CommitAsync(ct);
        }

        return RequestOutcome.Ok(current);
    }
}
