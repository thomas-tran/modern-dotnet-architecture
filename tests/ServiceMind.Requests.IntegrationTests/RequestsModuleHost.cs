using System.Security.Claims;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using ServiceMind.Requests.Features;
using Sinew;

namespace ServiceMind.Requests.IntegrationTests;

internal sealed record TestCaller(CallerKind Kind, string Tenant, string UserId, bool Reviewer = false) : ICallerContext
{
    public string? ServiceId => null;

    public DateTimeOffset? Deadline => null;

    public string? ActingFor => null;

    public IReadOnlyList<Claim> Claims =>
        Reviewer ? [new Claim(ClaimTypes.Role, RequestsAccess.ReviewerRole)] : [];
}

internal static class Actors
{
    public static TestCaller Maya { get; } = new(CallerKind.User, "inventory", "maya");
    public static TestCaller Priya { get; } = new(CallerKind.User, "inventory", "priya", Reviewer: true);
}

internal sealed class RolePolicy : IAccessPolicyEvaluator
{
    public ValueTask<AccessDecision> EvaluateAsync(string policy, ICallerContext caller, CancellationToken ct) =>
        new(policy == RequestsAccess.ReviewPolicy
            && caller.Claims.Any(claim => claim.Type == ClaimTypes.Role && claim.Value == RequestsAccess.ReviewerRole)
                ? AccessDecision.Allow
                : AccessDecision.Deny("reviewer-required"));
}

/// <summary>The Requests module wired as a host wires it, over whichever engine the test configures.</summary>
internal sealed class RequestsModuleHost : IAsyncDisposable
{
    private readonly ServiceProvider services;

    private RequestsModuleHost(ServiceProvider services) => this.services = services;

    public static FakeTimeProvider Time { get; } = new(new DateTimeOffset(2026, 12, 19, 9, 30, 0, TimeSpan.Zero));

    public static async Task<RequestsModuleHost> StartAsync(Action<RequestsOptions> engine, CancellationToken ct,
        Action<IServiceCollection>? register = null, Action<RequestsOptions>? options = null)
    {
        var collection = new ServiceCollection();
        collection.AddLogging();
        collection.AddSingleton<TimeProvider>(Time);
        collection.AddSingleton<IAccessPolicyEvaluator, RolePolicy>();
        register?.Invoke(collection);
        collection.AddRequestsModule(requests =>
        {
            engine(requests);
            requests.Reviewers.Add(new RequestsReviewer("inventory", "priya"));
            options?.Invoke(requests);
        });
        var services = collection.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
        await services.InitialiseRequestsModuleAsync(ct);
        return new RequestsModuleHost(services);
    }

    public async Task<DispatchResult<RequestOutcome>> SendAsync(ICallerContext caller, ICommand<RequestOutcome> command)
    {
        await using var scope = services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<ICallerContextAccessor>().Set(caller);
        return await scope.ServiceProvider.GetRequiredService<IDispatcher>()
            .TrySendAsync(command, TestContext.Current.CancellationToken);
    }

    /// <summary>Maya submits a case and confirms seven days, then three: revision 2, pending review.</summary>
    public async Task PendingAsync(string id)
    {
        Saved(await SendAsync(Actors.Maya, new SubmitRequest(id, "Development database.")));
        Saved(await SendAsync(Actors.Maya, new ConfirmTerms(id, 0, 7)));
        Saved(await SendAsync(Actors.Maya, new ConfirmTerms(id, 1, 3)));
    }

    public static CaseView Saved(DispatchResult<RequestOutcome> result)
    {
        Assert.True(result.IsSuccess, $"Dispatch failed: {result.Problem?.Code}");
        return Assert.IsType<RequestOutcome.Saved>(result.Value).Case;
    }

    public static void Changed(DispatchResult<RequestOutcome> result)
    {
        Assert.True(result.IsSuccess, $"Dispatch failed: {result.Problem?.Code}");
        Assert.Equal(RequestCodes.Changed, Assert.IsType<RequestOutcome.Conflict>(result.Value).Code);
    }

    public IServiceProvider Services => services;

    public async Task<DispatchResult<RequestOutcome>> QueryAsync(ICallerContext caller, IQuery<RequestOutcome> query)
    {
        await using var scope = services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<ICallerContextAccessor>().Set(caller);
        return await scope.ServiceProvider.GetRequiredService<IDispatcher>()
            .TrySendAsync(query, TestContext.Current.CancellationToken);
    }

    public async ValueTask DisposeAsync() => await services.DisposeAsync();
}
