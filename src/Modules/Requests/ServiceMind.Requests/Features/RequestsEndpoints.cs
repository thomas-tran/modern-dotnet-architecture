using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Sinew;

namespace ServiceMind.Requests.Features;

internal sealed record IntakeBody(string? Id, string? Ticket);

internal sealed record TermsBody(int ExpectedRevision, int Days, bool ReuseDatabase = false);

internal sealed record RevisionBody(int ExpectedRevision);

/// <summary>
/// The HTTP adapter. Each route builds one message and dispatches it through Sinew, which checks the declared caller
/// kind and policy before any handler runs. Every refusal is RFC 9457 problem details with a stable <c>reason</c>.
/// </summary>
internal static class RequestsEndpoints
{
    public static RouteGroupBuilder Map(IEndpointRouteBuilder endpoints)
    {
        var requests = endpoints.MapGroup("/requests");
        requests.MapPost("/", async (IntakeBody body, IDispatcher dispatcher, CancellationToken ct) =>
            ToHttp(await dispatcher.TrySendAsync(new SubmitRequest(body.Id, body.Ticket), ct)));
        requests.MapGet("/{id}", async (string id, IDispatcher dispatcher, CancellationToken ct) =>
            ToHttp(await dispatcher.TrySendAsync(new ReadRequest(id), ct)));
        requests.MapPut("/{id}/terms", async (string id, TermsBody body, IDispatcher dispatcher, CancellationToken ct) =>
            ToHttp(await dispatcher.TrySendAsync(new ConfirmTerms(id, body.ExpectedRevision, body.Days,
                body.ReuseDatabase), ct)));
        requests.MapPost("/{id}/approval", async (string id, RevisionBody body,
            [FromHeader(Name = "Idempotency-Key")] string? retryKey, IDispatcher dispatcher, CancellationToken ct) =>
            ToHttp(await dispatcher.TrySendAsync(new ApproveRequest(id, body.ExpectedRevision, retryKey), ct)));
        requests.MapPost("/{id}/cancellation", async (string id, RevisionBody body, IDispatcher dispatcher,
            CancellationToken ct) =>
            ToHttp(await dispatcher.TrySendAsync(new CancelRequest(id, body.ExpectedRevision), ct)));
        return requests;
    }

    /// <summary>Maps a dispatch result to HTTP: the case as JSON, or a problem with its <c>reason</c> code.</summary>
    public static IResult ToHttp(DispatchResult<RequestOutcome> result)
    {
        if (!result.IsSuccess)
        {
            // Sinew refused before the handler (caller kind, policy, shedding) or the handler failed. Sinew's own
            // detail names internal message types, so the response keeps only its stable code.
            var problem = result.Problem!;
            return problem.Kind == FailureKind.Error
                ? Problem(StatusCodes.Status500InternalServerError, "unexpected-failure", null)
                : Problem(problem.Status, problem.Code);
        }

        return result.Value switch
        {
            RequestOutcome.Saved { Created: true } saved =>
                TypedResults.Created($"/requests/{Uri.EscapeDataString(saved.Case.Id)}", saved.Case),
            RequestOutcome.Saved saved => TypedResults.Ok(saved.Case),
            RequestOutcome.NotFound => Problem(StatusCodes.Status404NotFound, RequestCodes.NotFound),
            RequestOutcome.Conflict conflict => Problem(StatusCodes.Status409Conflict, conflict.Code),
            RequestOutcome.Forbidden forbidden => Problem(StatusCodes.Status403Forbidden, forbidden.Code),
            RequestOutcome.Invalid invalid => Problem(StatusCodes.Status400BadRequest, invalid.Code),
            _ => Problem(StatusCodes.Status500InternalServerError, "unexpected-failure", null)
        };
    }

    /// <summary>A problem details body with the status's default type and title and a <c>reason</c> extension.</summary>
    public static ProblemHttpResult Problem(int status, string reason) => Problem(status, reason, Describe(reason));

    private static ProblemHttpResult Problem(int status, string reason, string? detail) =>
        TypedResults.Problem(detail: detail, statusCode: status,
            extensions: new Dictionary<string, object?> { ["reason"] = reason });

    /// <summary>The human-readable explanation of a reason code, or null when the code has none.</summary>
    internal static string? Describe(string reason) => reason switch
    {
        RequestCodes.NotFound => "No request with this ID is visible to the caller.",
        RequestCodes.Changed => "The request is not at the revision or state the caller expected. Read it again.",
        RequestCodes.SelfApproval => "The requester cannot approve their own request.",
        RequestCodes.HumanReviewerRequired => "Only a human reviewer can approve a request.",
        RequestCodes.OutsideCatalogue => "The catalogue offers a development database for 1 to 7 days.",
        RequestCodes.InvalidIntake =>
            "The ID must be 1 to 64 ASCII letters, digits or hyphens and the ticket 1 to 1000 characters.",
        RequestCodes.InvalidRetryKey =>
            "The Idempotency-Key must be 1 to 128 ASCII letters, digits, hyphens, underscores, dots or colons.",
        RequestCodes.RetryKeyReused => "This Idempotency-Key was already used for a different approval.",
        RequestCodes.ReuseUnavailable => "This environment provisions a separate database for each approved request.",
        RequestCodes.ReuseLimited => "Reusing the existing database is limited to named requesters and a shorter duration.",
        RequestCodes.EvidenceNotOpen => "Confirm the terms of the request before presenting evidence.",
        RequestCodes.ChallengeNotCurrent =>
            "The challenge was not issued for the current revision, has expired or was already used.",
        RequestCodes.InvalidPresentation => "Provide a presentation of 1 to 16000 characters.",
        RequestCodes.EvidenceRefused => "The presentation did not meet the issuer, account and disclosure policy.",
        RequestCodes.TrainingNotOpen => "Internal completion applies to an approved staff request only.",
        RequestCodes.TrainingNotAssigned => "Wait for the course assignment before recording completion.",
        "caller-kind-not-allowed" => "This kind of caller may not use this operation.",
        "policy-denied" => "The caller does not hold the role this operation requires.",
        _ => null
    };
}
