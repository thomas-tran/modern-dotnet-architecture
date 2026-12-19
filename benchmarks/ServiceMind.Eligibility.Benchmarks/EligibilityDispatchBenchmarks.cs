using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Configs;
using Microsoft.Extensions.DependencyInjection;
using Sinew;

namespace ServiceMind.Eligibility.Benchmarks;

/// <summary>
/// Chapter 31's comparison for CheckEligibility. The bare handler times the duration rule alone. Both protected paths
/// check the caller kind and the Requests.Review policy before the rule, so the ratio inside each category compares
/// equivalent work. Setup refuses to time the paths unless they give the same answers to an allowed and two denied
/// callers.
/// </summary>
[MemoryDiagnoser]
[CategoriesColumn]
[GroupBenchmarksBy(BenchmarkLogicalGroupRule.ByCategory)]
public class EligibilityDispatchBenchmarks
{
    private const string Ticket = "Development database for 7 days";

    // Built once, outside timing, for every path: the input, the container, and one scope per caller with that caller
    // already set, as the HTTP endpoint sets it for each request.
    private readonly CheckEligibility _query = new(Ticket);
    private readonly EligibilityHandler _handler = new();
    private readonly List<AsyncServiceScope> _scopes = [];
    private ServiceProvider _provider = null!;
    private CallerPaths _manager = null!;
    private CallerPaths _employee = null!;

    [GlobalSetup]
    public async Task SetupAsync()
    {
        // The same registrations as src/ServiceMind.Eligibility/Program.cs.
        _provider = new ServiceCollection()
            .AddSingleton<IAccessPolicyEvaluator, LabPolicies>()
            .AddSinew()
            .AddEligibilityModule()
            .BuildServiceProvider(validateScopes: true);
        _manager = PathsFor("manager");
        _employee = PathsFor("employee");
        var agent = PathsFor("agent");

        // Correctness before timing. The control is the bare handler's answer to the seven-day ticket.
        var control = await _handler.HandleAsync(_query, CancellationToken.None);
        Require("Bare handler", "the seven-day ticket", control, control with { Status = "eligible" });
        await RequireBothPathsAsync(_manager, control);
        await RequireBothPathsAsync(_employee, new Decision("denied", "policy-denied"));
        await RequireBothPathsAsync(agent, new Decision("denied", "caller-kind-not-allowed"));
    }

    [GlobalCleanup]
    public async Task CleanupAsync()
    {
        foreach (var scope in _scopes)
            await scope.DisposeAsync();
        await _provider.DisposeAsync();
    }

    [Benchmark(Baseline = true, Description = "Bare handler")]
    [BenchmarkCategory("Calculation only")]
    public ValueTask<Decision> BareHandler() => _handler.HandleAsync(_query, CancellationToken.None);

    [Benchmark(Baseline = true, Description = "Manual protected path")]
    [BenchmarkCategory("Caller allowed")]
    public ValueTask<Decision> ManualAllowed() => _manager.Manual.CheckAsync(_query, CancellationToken.None);

    [Benchmark(Description = "Generated protected path")]
    [BenchmarkCategory("Caller allowed")]
    public ValueTask<Decision> GeneratedAllowed() =>
        GeneratedProtectedPath.CheckAsync(_manager.Dispatcher, _query, CancellationToken.None);

    [Benchmark(Baseline = true, Description = "Manual protected path")]
    [BenchmarkCategory("Caller denied")]
    public ValueTask<Decision> ManualDenied() => _employee.Manual.CheckAsync(_query, CancellationToken.None);

    [Benchmark(Description = "Generated protected path")]
    [BenchmarkCategory("Caller denied")]
    public ValueTask<Decision> GeneratedDenied() =>
        GeneratedProtectedPath.CheckAsync(_employee.Dispatcher, _query, CancellationToken.None);

    private CallerPaths PathsFor(string actor)
    {
        var scope = _provider.CreateAsyncScope();
        _scopes.Add(scope);
        scope.ServiceProvider.GetRequiredService<ICallerContextAccessor>().Set(LabCaller.FromScenario(actor)!);
        return new(actor, new ManualProtectedPath(scope.ServiceProvider),
            scope.ServiceProvider.GetRequiredService<IDispatcher>());
    }

    private async Task RequireBothPathsAsync(CallerPaths paths, Decision expected)
    {
        Require("Manual protected path", paths.Actor, await paths.Manual.CheckAsync(_query, CancellationToken.None), expected);
        Require("Generated protected path", paths.Actor,
            await GeneratedProtectedPath.CheckAsync(paths.Dispatcher, _query, CancellationToken.None), expected);
    }

    private static void Require(string path, string caller, Decision actual, Decision expected)
    {
        if (actual != expected)
            throw new InvalidOperationException(
                $"{path} answered {caller} with {actual}; expected {expected}. " +
                "The paths do not do the same work, so they are not timed.");
    }

    private sealed record CallerPaths(string Actor, ManualProtectedPath Manual, IDispatcher Dispatcher);
}
