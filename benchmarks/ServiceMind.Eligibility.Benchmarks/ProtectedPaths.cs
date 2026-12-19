using Microsoft.Extensions.DependencyInjection;
using Sinew;

namespace ServiceMind.Eligibility.Benchmarks;

/// <summary>
/// The protected path written by hand: the checks that the Access attribute on CheckEligibility declares, then the
/// handler. Like Sinew's dispatcher, it reads the caller and the policy evaluator once per scope and resolves the
/// handler from the scope on each call.
/// </summary>
internal sealed class ManualProtectedPath(IServiceProvider scope)
{
    private readonly ICallerContextAccessor _callers = scope.GetRequiredService<ICallerContextAccessor>();
    private readonly IAccessPolicyEvaluator _policies = scope.GetRequiredService<IAccessPolicyEvaluator>();

    public async ValueTask<Decision> CheckAsync(CheckEligibility query, CancellationToken ct)
    {
        if (!_callers.HasCaller)
            return new Decision("denied", "no-caller-context");
        var caller = _callers.Current;
        if (caller.Kind != CallerKind.User)
            return new Decision("denied", "caller-kind-not-allowed");
        var access = await _policies.EvaluateAsync("Requests.Review", caller, ct);
        if (!access.Allowed)
            return new Decision("denied", "policy-denied");
        var handler = scope.GetRequiredService<EligibilityHandler>();
        return await handler.HandleAsync(query, ct);
    }
}

/// <summary>
/// The protected path through Sinew's generated route, as the HTTP endpoint calls it. A denial becomes the same
/// Decision the endpoint writes in its 403 body.
/// </summary>
internal static class GeneratedProtectedPath
{
    public static async ValueTask<Decision> CheckAsync(IDispatcher dispatcher, CheckEligibility query, CancellationToken ct)
    {
        var result = await dispatcher.TrySendAsync(query, ct);
        if (result.IsSuccess)
            return result.Value!;
        return result.Failure == FailureKind.Denied
            ? new Decision("denied", result.Problem!.Code)
            : throw new InvalidOperationException($"Unexpected dispatch failure: {result.Problem!.Code}.");
    }
}
