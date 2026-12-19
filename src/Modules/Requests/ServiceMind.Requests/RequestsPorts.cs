using Sinew;

namespace ServiceMind.Requests;

/// <summary>What intake records about a requester: the reviewer their cases go to, if any, and contractor status.</summary>
public sealed record RequesterProfile(string? AssignedReviewer, bool Contractor);

/// <summary>
/// Describes the requester at intake from the host's identity data. Without a registration every case goes to any
/// reviewer with a grant in the tenant and no requester is a contractor.
/// </summary>
public interface IRequesterProfiles
{
    ValueTask<RequesterProfile> DescribeAsync(ICallerContext requester, CancellationToken ct);
}

/// <summary>A presentation of training evidence, with the challenge it answers and the case revision it is bound to.</summary>
public sealed record EvidencePresentation(
    string Tenant,
    string RequestId,
    int Revision,
    string Subject,
    string Nonce,
    DateTimeOffset ChallengeExpiresAt,
    string Presentation);

/// <summary>The verifier's answer: accepted with the disclosed claims and the evidence expiry, or refused.</summary>
public sealed record EvidenceAssessment(bool Accepted, string? Course, IReadOnlyList<string> Disclosed,
    DateTimeOffset ExpiresAt)
{
    public static EvidenceAssessment Refused { get; } = new(false, null, [], DateTimeOffset.MinValue);
}

/// <summary>
/// Verifies a presentation against the trusted issuer, the challenge nonce and the minimum-disclosure policy. The host
/// supplies it because issuer keys and trust configuration belong to the deployment, not to the module.
/// </summary>
public interface IEvidenceVerifier
{
    ValueTask<EvidenceAssessment> VerifyAsync(EvidencePresentation presentation, CancellationToken ct);
}

/// <summary>
/// Whether the training assignment for a case has been made, so a completion can be recorded against it. A host that
/// composes Fulfilment answers from Fulfilment's reader; without a registration every assignment counts as made.
/// </summary>
public interface ITrainingAssignments
{
    ValueTask<bool> IsAssignedAsync(string tenant, string requestId, CancellationToken ct);
}

internal sealed class DefaultRequesterProfiles : IRequesterProfiles
{
    public ValueTask<RequesterProfile> DescribeAsync(ICallerContext requester, CancellationToken ct) =>
        ValueTask.FromResult(new RequesterProfile(null, false));
}

internal sealed class AssumedTrainingAssignments : ITrainingAssignments
{
    public ValueTask<bool> IsAssignedAsync(string tenant, string requestId, CancellationToken ct) =>
        ValueTask.FromResult(true);
}

internal sealed class NoEvidenceVerifier : IEvidenceVerifier
{
    public ValueTask<EvidenceAssessment> VerifyAsync(EvidencePresentation presentation, CancellationToken ct) =>
        ValueTask.FromResult(EvidenceAssessment.Refused);
}
