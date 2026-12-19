using ServiceMind.Requests.Domain;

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
    public sealed record Saved(CaseView Case, bool Created = false) : RequestOutcome;

    /// <summary>No case the caller may see. A hidden case and a missing case are indistinguishable.</summary>
    public sealed record NotFound : RequestOutcome;

    /// <summary>The case is not at the revision or state the caller expected, or a retry key was reused.</summary>
    public sealed record Conflict(string Code) : RequestOutcome;

    /// <summary>The caller may see the case but may not take this action.</summary>
    public sealed record Forbidden(string Code) : RequestOutcome;

    /// <summary>The input is outside what the operation accepts.</summary>
    public sealed record Invalid(string Code) : RequestOutcome;

    public static RequestOutcome Ok(RequestCase saved) => new Saved(CaseView.From(saved));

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
}
