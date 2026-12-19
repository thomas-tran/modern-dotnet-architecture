using System.Security.Claims;
using Microsoft.Extensions.DependencyInjection;
using ServiceMind.Requests.Contracts;
using ServiceMind.Requests.Domain;
using ServiceMind.Requests.Features;
using Sinew;

namespace ServiceMind.Requests.IntegrationTests;

internal sealed record OnboardingCaller(CallerKind Kind, string Tenant, string? UserId, string? ServiceId = null,
    string? ActingFor = null, params string[] Roles) : ICallerContext
{
    public DateTimeOffset? Deadline => null;

    public IReadOnlyList<Claim> Claims => Roles.Select(role => new Claim(ClaimTypes.Role, role)).ToList();
}

internal sealed class ContractorDaniel : IRequesterProfiles
{
    public ValueTask<RequesterProfile> DescribeAsync(ICallerContext requester, CancellationToken ct) =>
        ValueTask.FromResult(new RequesterProfile("priya", requester.UserId == "daniel"));
}

internal sealed class AcceptingVerifier : IEvidenceVerifier
{
    public ValueTask<EvidenceAssessment> VerifyAsync(EvidencePresentation presentation, CancellationToken ct) =>
        ValueTask.FromResult(new EvidenceAssessment(true, "inventory-safe-development", ["course"],
            presentation.ChallengeExpiresAt.AddHours(1)));
}

/// <summary>
/// The onboarding columns and tables on each engine: intake facts, the reuse term, list order, delegation, evidence
/// challenges and receipts, and the reader Fulfilment uses. The SQL differs per engine, so both run the same steps.
/// </summary>
public abstract class OnboardingStoreTests : IAsyncLifetime
{
    private static readonly OnboardingCaller Maya = new(CallerKind.User, "inventory", "maya");
    private static readonly OnboardingCaller Daniel = new(CallerKind.User, "inventory", "daniel");
    private static readonly OnboardingCaller Oliver = new(CallerKind.User, "inventory", "oliver", null, null,
        RequestsAccess.OperatorRole);
    private static readonly OnboardingCaller Assistant = new(CallerKind.Agent, "inventory", null, "assistant", "maya");

    private Engine engine = null!;
    private RequestsModuleHost module = null!;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        engine = await CreateEngineAsync(Token);
        module = await RequestsModuleHost.StartAsync(engine.Configure, Token,
            services =>
            {
                services.AddSingleton<IRequesterProfiles, ContractorDaniel>();
                services.AddSingleton<IEvidenceVerifier, AcceptingVerifier>();
            },
            options => options.AllowDatabaseReuse(3, "maya"));
    }

    public async ValueTask DisposeAsync()
    {
        await module.DisposeAsync();
        await engine.DisposeAsync();
    }

    protected abstract Task<Engine> CreateEngineAsync(CancellationToken ct);

    [Fact]
    public async Task Onboarding_terms_round_trip_through_the_store()
    {
        Assert.True((await module.SendAsync(Maya, new SubmitRequest("P12", "Database.",
            new CaseCandidate(null, "rules fallback", "No duration named.")))).IsSuccess);
        Assert.True((await module.SendAsync(Daniel, new SubmitRequest("P84", "Database.",
            new CaseCandidate(3, "rules fallback", "Three days.")))).IsSuccess);
        Assert.True((await module.SendAsync(Maya, new ConfirmTerms("P12", 0, 3, true))).IsSuccess);
        Assert.True((await module.SendAsync(Daniel, new ConfirmTerms("P84", 0, 3))).IsSuccess);

        var maya = Source(await module.QueryAsync(Oliver, new ReadRequest("P12")));
        Assert.Equal((1, 3, true, "priya", false), (maya.Revision, maya.Days, maya.ReuseDatabase, maya.AssignedReviewer,
            maya.Contractor));
        Assert.Equal(new CaseCandidate(null, "rules fallback", "No duration named."), maya.Candidate);
        var daniel = Source(await module.QueryAsync(Oliver, new ReadRequest("P84")));
        Assert.Equal((true, 3), (daniel.Contractor, daniel.Candidate!.Days));
        var listed = Assert.IsType<RequestOutcome.Listed>((await module.QueryAsync(Oliver, new ListRequests())).Value);
        Assert.Equal(["P84", "P12"], listed.Cases.Select(item => item.Id));

        Assert.True((await module.SendAsync(Maya, new SetDelegation("P12", "assistant", true))).IsSuccess);
        Assert.Equal("P12", Source(await module.QueryAsync(Assistant, new ReadDelegated("P12"))).Id);
        Assert.True((await module.SendAsync(Maya, new SetDelegation("P12", "assistant", false))).IsSuccess);
        Assert.IsType<RequestOutcome.NotFound>((await module.QueryAsync(Assistant, new ReadDelegated("P12"))).Value);

        var challenge = Assert.IsType<RequestOutcome.Challenged>(
            (await module.SendAsync(Daniel, new CreateEvidenceChallenge("P84"))).Value).Challenge;
        Assert.IsType<RequestOutcome.Challenged>(
            (await module.QueryAsync(Daniel, new FindEvidenceChallenge("P84", challenge.Nonce))).Value);
        Assert.IsType<RequestOutcome.EvidenceRecorded>(
            (await module.SendAsync(Daniel, new AcceptEvidence("P84", challenge.Nonce, "presentation"))).Value);
        Assert.IsType<RequestOutcome.Conflict>(
            (await module.SendAsync(Daniel, new AcceptEvidence("P84", challenge.Nonce, "presentation"))).Value);

        var reader = module.Services.GetRequiredService<IRequestsReader>();
        Assert.Equal(new RequestStartFacts(false, "daniel", true, false, 3, true),
            await reader.CheckStartAsync("inventory", "P84", 1, Token));
        Assert.Equal(new RequestStartFacts(false, "maya", false, true, 3, false),
            await reader.CheckStartAsync("inventory", "P12", 1, Token));
    }

    private static RequestCase Source(DispatchResult<RequestOutcome> result)
    {
        Assert.True(result.IsSuccess, $"Dispatch failed: {result.Problem?.Code}");
        return Assert.IsType<RequestOutcome.Saved>(result.Value).Source!;
    }
}

public sealed class SqliteOnboardingStoreTests : OnboardingStoreTests
{
    protected override Task<Engine> CreateEngineAsync(CancellationToken ct) => Task.FromResult<Engine>(new SqliteEngine());
}

[Collection(PostgresCollection.Name)]
public sealed class PostgreSqlOnboardingStoreTests(PostgresContainer postgres) : OnboardingStoreTests
{
    protected override async Task<Engine> CreateEngineAsync(CancellationToken ct) =>
        new PostgreSqlEngine(await postgres.CreateDatabaseAsync(ct));
}
