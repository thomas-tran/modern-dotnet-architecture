using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using ServiceMind.Requests.Features;
using Sinew;

namespace ServiceMind.Requests.UnitTests;

/// <summary>
/// The Requests module over its own temporary SQLite file, with a fake clock. Each call runs in a new scope with the
/// caller set, and goes through Sinew's dispatcher, so the [Access] declarations apply as they do over HTTP.
/// </summary>
internal sealed class StoreHarness : IDisposable
{
    public const string CaseId = "R42";
    public const string Ticket = "Development database for 7 days.";

    private readonly ServiceProvider services;

    public StoreHarness(TimeSpan? receiptRetention = null, Action<IServiceCollection>? register = null,
        Action<RequestsOptions>? options = null)
    {
        var collection = new ServiceCollection();
        collection.AddLogging();
        collection.AddSingleton<TimeProvider>(Time);
        collection.AddSingleton<Sinew.IAccessPolicyEvaluator, RolePolicy>();
        register?.Invoke(collection);
        collection.AddRequestsModule(requests =>
        {
            requests.UseSqlite(Database.FilePath);
            foreach (var grant in Actors.Grants)
                requests.Reviewers.Add(grant);
            if (receiptRetention is { } retention)
                requests.ReceiptRetention = retention;
            options?.Invoke(requests);
        });
        services = collection.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
        services.InitialiseRequestsModuleAsync(Token).GetAwaiter().GetResult();
    }

    public TemporaryDatabase Database { get; } = new();

    public FakeTimeProvider Time { get; } = new(new DateTimeOffset(2026, 12, 19, 9, 30, 0, TimeSpan.Zero));

    public IServiceProvider Services => services;

    public static CancellationToken Token => TestContext.Current.CancellationToken;

    public Task<DispatchResult<RequestOutcome>> Submit(ICallerContext caller, string? id, string? ticket) =>
        SendAsync(caller, new SubmitRequest(id, ticket));

    public Task<DispatchResult<RequestOutcome>> Read(ICallerContext caller, string id = CaseId) =>
        QueryAsync(caller, new ReadRequest(id));

    public Task<DispatchResult<RequestOutcome>> Confirm(ICallerContext caller, int expected, int days,
        string id = CaseId) =>
        SendAsync(caller, new ConfirmTerms(id, expected, days));

    public Task<DispatchResult<RequestOutcome>> Approve(ICallerContext caller, int expected, string? retryKey = null,
        string id = CaseId) =>
        SendAsync(caller, new ApproveRequest(id, expected, retryKey));

    public Task<DispatchResult<RequestOutcome>> Cancel(ICallerContext caller, int expected, string id = CaseId) =>
        SendAsync(caller, new CancelRequest(id, expected));

    /// <summary>Maya submits R42 and confirms each set of terms in turn; the last one is pending review.</summary>
    public async Task<CaseView> Pending(params int[] terms)
    {
        var current = Expect.Saved(await Submit(Actors.Maya, CaseId, Ticket), created: true);
        foreach (var days in terms)
            current = Expect.Saved(await Confirm(Actors.Maya, current.Revision, days));
        return current;
    }

    /// <summary>R42 at revision 2 (seven days, then three) approved by Priya.</summary>
    public async Task<CaseView> Approved(string? retryKey = null)
    {
        var pending = await Pending(7, 3);
        return Expect.Saved(await Approve(Actors.Priya, pending.Revision, retryKey));
    }

    public async Task<CaseView> ReadSaved(string id = CaseId) => Expect.Saved(await Read(Actors.Maya, id));

    public async Task<DispatchResult<RequestOutcome>> SendAsync(ICallerContext caller, ICommand<RequestOutcome> command)
    {
        await using var scope = services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<ICallerContextAccessor>().Set(caller);
        return await scope.ServiceProvider.GetRequiredService<IDispatcher>().TrySendAsync(command, Token);
    }

    public void Dispose()
    {
        services.Dispose();
        Database.Dispose();
    }

    public async Task<DispatchResult<RequestOutcome>> QueryAsync(ICallerContext caller, IQuery<RequestOutcome> query)
    {
        await using var scope = services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<ICallerContextAccessor>().Set(caller);
        return await scope.ServiceProvider.GetRequiredService<IDispatcher>().TrySendAsync(query, Token);
    }
}

internal static class Expect
{
    public static CaseView Saved(DispatchResult<RequestOutcome> result, bool created = false)
    {
        Assert.True(result.IsSuccess, $"Dispatch failed: {result.Problem?.Code}");
        var saved = Assert.IsType<RequestOutcome.Saved>(result.Value);
        Assert.Equal(created, saved.Created);
        return saved.Case;
    }

    public static void Hidden(DispatchResult<RequestOutcome> result)
    {
        Assert.True(result.IsSuccess, $"Dispatch failed: {result.Problem?.Code}");
        Assert.IsType<RequestOutcome.NotFound>(result.Value);
    }

    public static void Changed(DispatchResult<RequestOutcome> result) =>
        Assert.Equal(RequestCodes.Changed, Assert.IsType<RequestOutcome.Conflict>(Value(result)).Code);

    public static void Conflict(DispatchResult<RequestOutcome> result, string code) =>
        Assert.Equal(code, Assert.IsType<RequestOutcome.Conflict>(Value(result)).Code);

    public static void Forbidden(DispatchResult<RequestOutcome> result, string code) =>
        Assert.Equal(code, Assert.IsType<RequestOutcome.Forbidden>(Value(result)).Code);

    public static void Invalid(DispatchResult<RequestOutcome> result, string code) =>
        Assert.Equal(code, Assert.IsType<RequestOutcome.Invalid>(Value(result)).Code);

    /// <summary>Sinew refused the call before any handler ran.</summary>
    public static void Denied(DispatchResult<RequestOutcome> result, string code)
    {
        Assert.False(result.IsSuccess);
        Assert.Equal(FailureKind.Denied, result.Failure);
        Assert.Equal(code, result.Problem!.Code);
    }

    /// <summary>Decision and operation identifiers are GUIDs in the "N" format.</summary>
    public static void Identifier(string? value)
    {
        Assert.NotNull(value);
        Assert.Matches("^[0-9a-f]{32}$", value);
    }

    private static RequestOutcome? Value(DispatchResult<RequestOutcome> result)
    {
        Assert.True(result.IsSuccess, $"Dispatch failed: {result.Problem?.Code}");
        return result.Value;
    }
}
