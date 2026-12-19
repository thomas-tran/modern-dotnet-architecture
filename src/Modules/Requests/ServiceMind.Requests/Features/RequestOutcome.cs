using System.Security.Claims;
using ServiceMind.Requests.Domain;
using ServiceMind.Requests.Persistence;
using Sinew;

namespace ServiceMind.Requests.Features;

/// <summary>The case as the HTTP API returns it: seven fields, the same for every operation.</summary>
internal sealed record CaseView(
    string Id,
    string Ticket,
    string State,
    int Revision,
    int? Days,
    string? DecisionId,
    string? OperationId)
{
    public static CaseView From(RequestCase saved) =>
        new(saved.Id, saved.Ticket, saved.State, saved.Revision, saved.Days, saved.DecisionId, saved.OperationId);
}

/// <summary>
/// What a Requests operation returns. Expected refusals are values, not exceptions, so a handler reads as its rules
/// and the endpoint maps each kind to one HTTP status and problem type.
/// </summary>
internal abstract record RequestOutcome
{
    private RequestOutcome()
    {
    }

    /// <summary>The saved case. <paramref name="Created"/> is true only for a new intake.</summary>
    public sealed record Saved(CaseView Case, bool Created = false) : RequestOutcome
    {
        /// <summary>The case as stored, with the terms and intake facts the seven-field view leaves out.</summary>
        public RequestCase? Source { get; init; }
    }

    /// <summary>The cases the caller may see, newest first.</summary>
    public sealed record Listed(IReadOnlyList<RequestCase> Cases) : RequestOutcome;

    /// <summary>An agent's read grant was set: enabled or revoked, and how long an enabled grant lasts.</summary>
    public sealed record Delegated(bool Enabled, TimeSpan Lifetime) : RequestOutcome;

    /// <summary>A challenge the requester answers with a presentation, bound to the current revision.</summary>
    public sealed record Challenged(EvidenceChallenge Challenge) : RequestOutcome;

    /// <summary>Evidence was verified and recorded for the case revision.</summary>
    public sealed record EvidenceRecorded(string Id, int Revision, string Course, IReadOnlyList<string> Disclosed,
        DateTimeOffset ExpiresAt) : RequestOutcome;

    /// <summary>The input was well formed but did not meet the policy, such as evidence that did not verify.</summary>
    public sealed record Unprocessable(string Code) : RequestOutcome;

    /// <summary>No case the caller may see. A hidden case and a missing case are indistinguishable.</summary>
    public sealed record NotFound : RequestOutcome;

    /// <summary>The case is not at the revision or state the caller expected, or a retry key was reused.</summary>
    public sealed record Conflict(string Code) : RequestOutcome;

    /// <summary>The caller may see the case but may not take this action.</summary>
    public sealed record Forbidden(string Code) : RequestOutcome;

    /// <summary>The input is outside what the operation accepts.</summary>
    public sealed record Invalid(string Code) : RequestOutcome;

    public static RequestOutcome Ok(RequestCase saved) => new Saved(CaseView.From(saved)) { Source = saved };

    public static RequestOutcome Hidden { get; } = new NotFound();

    public static RequestOutcome Stale { get; } = new Conflict(RequestCodes.Changed);
}

/// <summary>The stable <c>reason</c> codes clients and the book's lab scripts match on.</summary>
internal static class RequestCodes
{
    public const string NotFound = "request-not-found";
    public const string Changed = "request-changed";
    public const string SelfApproval = "self-approval";
    public const string HumanReviewerRequired = "human-reviewer-required";
    public const string OutsideCatalogue = "duration-outside-catalogue";
    public const string InvalidIntake = "invalid-intake";
    public const string InvalidRetryKey = "invalid-retry-key";
    public const string RetryKeyReused = "retry-key-reused";
    public const string ReuseUnavailable = "database-reuse-unavailable";
    public const string ReuseLimited = "database-reuse-limited";
    public const string EvidenceNotOpen = "evidence-not-open";
    public const string ChallengeNotCurrent = "challenge-not-current";
    public const string InvalidPresentation = "invalid-presentation";
    public const string EvidenceRefused = "evidence-refused";
    public const string TrainingNotOpen = "training-not-open";
    public const string TrainingNotAssigned = "training-not-assigned";
}

/// <summary>The role claims a host maps its identities to.</summary>
internal static class RequestRoles
{
    public static bool IsOperator(ICallerContext? caller) =>
        caller is { Kind: CallerKind.User }
        && caller.Claims.Any(claim => claim.Type == ClaimTypes.Role && claim.Value == RequestsAccess.OperatorRole);
}
