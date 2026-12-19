using System.Net;

namespace ServiceMind.Requests.Api;

/// <summary>
/// The host's own refusals, in the same problem details shape as the module's: a status, a detail sentence and a
/// stable <c>reason</c> that scripts match on.
/// </summary>
internal static class LabProblems
{
    public static IResult NotLoopback { get; } = Problem(StatusCodes.Status403Forbidden, "loopback-required",
        "This synthetic lab answers only callers on this computer.");

    public static IResult ActorRequired { get; } = Problem(StatusCodes.Status401Unauthorized, "lab-actor-required",
        "Name a lab actor in the X-Lab-Actor header: maya, priya, other-reviewer or assistant.");

    /// <summary>IPv4 or IPv6 loopback, including an IPv4 loopback address mapped to IPv6.</summary>
    public static bool IsLoopback(IPAddress? remote) =>
        remote is not null && IPAddress.IsLoopback(remote.IsIPv4MappedToIPv6 ? remote.MapToIPv4() : remote);

    /// <summary>An empty error response from routing or body binding, before any handler ran.</summary>
    public static IResult ForStatus(HttpContext http) => http.Response.StatusCode switch
    {
        StatusCodes.Status400BadRequest => Problem(StatusCodes.Status400BadRequest, "invalid-body",
            "The request body is missing or is not the JSON this operation expects."),
        StatusCodes.Status404NotFound => Problem(StatusCodes.Status404NotFound, "route-not-found",
            "No Requests operation has this path."),
        StatusCodes.Status405MethodNotAllowed => Problem(StatusCodes.Status405MethodNotAllowed, "method-not-allowed",
            "This path does not accept that HTTP method."),
        StatusCodes.Status415UnsupportedMediaType => Problem(StatusCodes.Status415UnsupportedMediaType, "json-required",
            "Send the request body as application/json."),
        var status => Problem(status, "request-failed", "The request could not be completed.")
    };

    private static IResult Problem(int status, string reason, string detail) =>
        TypedResults.Problem(detail, statusCode: status,
            extensions: new Dictionary<string, object?> { ["reason"] = reason });
}
