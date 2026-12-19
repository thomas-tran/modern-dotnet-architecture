using Sinew;

namespace ServiceMind.ServiceDesk;

internal static class DispatchHttp
{
    internal static IResult ToHttp(DispatchResult<DemoReply> result)
    {
        if (result.IsSuccess) return result.Value!.ToHttp();
        return result.Failure == FailureKind.Denied
            ? Results.Json(new { reason = result.Problem!.Code }, statusCode: 403)
            : Results.Json(new { reason = "The operation did not complete." }, statusCode: 500);
    }
}
