using System.Security.Claims;
using Microsoft.Extensions.DependencyInjection;
using ServiceMind.Requests.Contracts;
using ServiceMind.Requests.Domain;
using ServiceMind.Requests.Features;
using Sinew;

namespace ServiceMind.Requests.UnitTests;

/// <summary>A caller with explicit roles and, for an agent, the person it acts for.</summary>
internal sealed record RoleCaller(CallerKind Kind, string Tenant, string? UserId, string? ServiceId = null,
    string? ActingFor = null, params string[] Roles) : ICallerContext
{
    public DateTimeOffset? Deadline => null;

    public IReadOnlyList<Claim> Claims => Roles.Select(role => new Claim(ClaimTypes.Role, role)).ToList();
}

/// <summary>The onboarding cast: Daniel is a contractor, Oliver an operator and training verifier.</summary>
internal static class Cast
{
    public static RoleCaller Maya { get; } = new(CallerKind.User, "inventory", "maya");
    public static RoleCaller Daniel { get; } = new(CallerKind.User, "inventory", "daniel");
    public static RoleCaller Priya { get; } = new(CallerKind.User, "inventory", "priya", Roles: RequestsAccess.ReviewerRole);
    public static RoleCaller Ravi { get; } = new(CallerKind.User, "inventory", "ravi", Roles: RequestsAccess.ReviewerRole);
    public static RoleCaller Oliver { get; } = new(CallerKind.User, "inventory", "oliver", null, null,
        RequestsAccess.OperatorRole, RequestsAccess.TrainerRole);
    public static RoleCaller Assistant { get; } = new(CallerKind.Agent, "inventory", null, "assistant", "maya");
    public static RoleCaller LearningSystem { get; } = new(CallerKind.Workload, "inventory", "learning-system",
        "training-verifier", null, RequestsAccess.TrainerRole);
    public static RoleCaller OtherAgent { get; } = new(CallerKind.Agent, "inventory", null, "assistant", "daniel");
}

/// <summary>Priya reviews every case; Daniel is the only contractor.</summary>
internal sealed class CastProfiles : IRequesterProfiles
{
    public ValueTask<RequesterProfile> DescribeAsync(ICallerContext requester, CancellationToken ct) =>
        ValueTask.FromResult(new RequesterProfile("priya", requester.UserId == "daniel"));
}

/// <summary>Accepts any presentation except the text "refuse", with a disclosure and an expiry an hour ahead.</summary>
internal sealed class StubVerifier(TimeProvider time) : IEvidenceVerifier
{
    public List<EvidencePresentation> Seen { get; } = [];

    public ValueTask<EvidenceAssessment> VerifyAsync(EvidencePresentation presentation, CancellationToken ct)
    {
        Seen.Add(presentation);
        return ValueTask.FromResult(presentation.Presentation == "refuse"
            ? EvidenceAssessment.Refused
            : new EvidenceAssessment(true, "inventory-safe-development", ["course", "trainingPassed"],
                time.GetUtcNow().AddHours(1)));
    }
}

internal sealed class SwitchableAssignments : ITrainingAssignments
{
    public bool Assigned { get; set; } = true;

    public ValueTask<bool> IsAssignedAsync(string tenant, string requestId, CancellationToken ct) =>
        ValueTask.FromResult(Assigned);
}

internal sealed class CompletedCourse : ITrainingCompletionSource
{
    public TimeSpan PollInterval => TimeSpan.FromSeconds(1);

    public List<TrainingCheck> Checked { get; } = [];

    public ValueTask<bool> IsCompleteAsync(TrainingCheck check, CancellationToken ct)
    {
        Checked.Add(check);
        return ValueTask.FromResult(true);
    }
}

/// <summary>
/// The onboarding terms the demo needs from Requests: intake facts, per-case reviewer assignment, the database-reuse
/// term, operator and list reads, delegated agent reads, training evidence and the reader other modules use.
/// </summary>
public sealed class OnboardingTermsTests : IDisposable
{
    private readonly StubVerifier verifier;
    private readonly SwitchableAssignments assignments = new();
    private readonly CompletedCourse course = new();
    private readonly StoreHarness lab;

    public OnboardingTermsTests()
    {
        StubVerifier? created = null;
        lab = new StoreHarness(register: services =>
            {
                services.AddSingleton<IRequesterProfiles, CastProfiles>();
                services.AddSingleton<IEvidenceVerifier>(provider =>
                    created ??= new StubVerifier(provider.GetRequiredService<TimeProvider>()));
                services.AddSingleton<ITrainingAssignments>(assignments);
                services.AddSingleton<ITrainingCompletionSource>(course);
            },
            options: requests =>
            {
                requests.Reviewers.Add(new RequestsReviewer("inventory", "ravi"));
                requests.AllowDatabaseReuse(3, "maya");
            });
        verifier = (StubVerifier)lab.Services.GetRequiredService<IEvidenceVerifier>();
    }

    public void Dispose() => lab.Dispose();

    [Fact]
    public async Task Intake_records_the_assigned_reviewer_the_contractor_flag_and_the_candidate()
    {
        var created = Source(await lab.SendAsync(Cast.Daniel,
            new SubmitRequest("P84", "Contractor access.", new CaseCandidate(3, "rules fallback", "Three days named."))));

        Assert.Equal(("priya", true), (created.AssignedReviewer, created.Contractor));
        var read = Source(await lab.QueryAsync(Cast.Daniel, new ReadRequest("P84")));
        Assert.Equal(new CaseCandidate(3, "rules fallback", "Three days named."), read.Candidate);
        Assert.Equal(("priya", true), (read.AssignedReviewer, read.Contractor));
    }

    [Fact]
    public async Task A_case_assigned_to_one_reviewer_is_hidden_from_another_reviewer_with_a_grant()
    {
        await Pending(Cast.Maya, "P12");

        Assert.Equal("P12", Source(await lab.QueryAsync(Cast.Priya, new ReadRequest("P12"))).Id);
        Expect.Hidden(await lab.QueryAsync(Cast.Ravi, new ReadRequest("P12")));
        Expect.Hidden(await lab.SendAsync(Cast.Ravi, new ApproveRequest("P12", 1, "ravi-key")));
    }

    [Fact]
    public async Task Reuse_is_a_term_the_policy_limits_by_requester_and_duration()
    {
        await lab.SendAsync(Cast.Maya, new SubmitRequest("P12", "Database."));
        await lab.SendAsync(Cast.Daniel, new SubmitRequest("P84", "Database."));

        Expect.Invalid(await lab.SendAsync(Cast.Maya, new ConfirmTerms("P12", 0, 5, true)), RequestCodes.ReuseLimited);
        Expect.Invalid(await lab.SendAsync(Cast.Daniel, new ConfirmTerms("P84", 0, 3, true)), RequestCodes.ReuseLimited);
        var reused = Source(await lab.SendAsync(Cast.Maya, new ConfirmTerms("P12", 0, 3, true)));
        Assert.Equal((1, 3, true), (reused.Revision, reused.Days, reused.ReuseDatabase));
        Assert.Equal(1, Source(await lab.SendAsync(Cast.Maya, new ConfirmTerms("P12", 1, 3, true))).Revision);
        var separate = Source(await lab.SendAsync(Cast.Maya, new ConfirmTerms("P12", 1, 3, false)));
        Assert.Equal((2, false), (separate.Revision, separate.ReuseDatabase));
        Assert.False(Source(await lab.QueryAsync(Cast.Maya, new ReadRequest("P12"))).ReuseDatabase);
    }

    [Fact]
    public async Task Without_a_reuse_policy_reuse_is_refused()
    {
        using var plain = new StoreHarness();
        await plain.Pending(3);

        Expect.Invalid(await plain.SendAsync(Actors.Maya, new ConfirmTerms(StoreHarness.CaseId, 1, 3, true)),
            RequestCodes.ReuseUnavailable);
    }

    [Fact]
    public async Task An_operator_reads_and_lists_every_case_and_others_list_only_what_they_may_see()
    {
        await Pending(Cast.Maya, "P12");
        await lab.SendAsync(Cast.Daniel, new SubmitRequest("P84", "Database."));

        Assert.Equal("P12", Source(await lab.QueryAsync(Cast.Oliver, new ReadRequest("P12"))).Id);
        Assert.Equal(["P12", "P84"], await Listed(Cast.Oliver));
        Assert.Equal(["P12"], await Listed(Cast.Maya));
        Assert.Equal(["P12", "P84"], await Listed(Cast.Priya));
        Assert.Empty(await Listed(Cast.Ravi));
    }

    [Fact]
    public async Task An_agent_reads_only_while_it_acts_for_the_requester_under_a_current_grant()
    {
        await Pending(Cast.Maya, "P12");
        Expect.Hidden(await lab.QueryAsync(Cast.Assistant, new ReadDelegated("P12")));
        Expect.Denied(await lab.QueryAsync(Cast.Assistant, new ReadRequest("P12")), "caller-kind-not-allowed");

        Expect.Hidden(await lab.SendAsync(Cast.Daniel, new SetDelegation("P12", "assistant", true)));
        var granted = Assert.IsType<RequestOutcome.Delegated>((await lab.SendAsync(Cast.Maya,
            new SetDelegation("P12", "assistant", true))).Value);
        Assert.Equal(TimeSpan.FromMinutes(10), granted.Lifetime);
        Assert.Equal("P12", Source(await lab.QueryAsync(Cast.Assistant, new ReadDelegated("P12"))).Id);
        Expect.Hidden(await lab.QueryAsync(Cast.OtherAgent, new ReadDelegated("P12")));

        await lab.SendAsync(Cast.Maya, new SetDelegation("P12", "assistant", false));
        Expect.Hidden(await lab.QueryAsync(Cast.Assistant, new ReadDelegated("P12")));

        await lab.SendAsync(Cast.Maya, new SetDelegation("P12", "assistant", true));
        lab.Time.Advance(TimeSpan.FromMinutes(10));
        Expect.Hidden(await lab.QueryAsync(Cast.Assistant, new ReadDelegated("P12")));
    }

    [Fact]
    public async Task Evidence_answers_a_challenge_bound_to_the_current_revision_once()
    {
        await Pending(Cast.Daniel, "P84");
        Expect.Hidden(await lab.SendAsync(Cast.Maya, new CreateEvidenceChallenge("P84")));
        var first = Challenge(await lab.SendAsync(Cast.Daniel, new CreateEvidenceChallenge("P84")));
        Assert.Equal((1, 48), (first.Revision, first.Nonce.Length));

        await lab.SendAsync(Cast.Daniel, new ConfirmTerms("P84", 1, 2));
        Expect.Conflict(await lab.QueryAsync(Cast.Daniel, new FindEvidenceChallenge("P84", first.Nonce)),
            RequestCodes.ChallengeNotCurrent);
        Expect.Conflict(await lab.SendAsync(Cast.Daniel, new AcceptEvidence("P84", first.Nonce, "presentation")),
            RequestCodes.ChallengeNotCurrent);

        var current = Challenge(await lab.SendAsync(Cast.Daniel, new CreateEvidenceChallenge("P84")));
        Expect.Invalid(await lab.SendAsync(Cast.Daniel, new AcceptEvidence("P84", current.Nonce, "")),
            RequestCodes.InvalidPresentation);
        Assert.Equal(RequestCodes.EvidenceRefused, Assert.IsType<RequestOutcome.Unprocessable>((await lab.SendAsync(
            Cast.Daniel, new AcceptEvidence("P84", current.Nonce, "refuse"))).Value).Code);
        Expect.Conflict(await lab.SendAsync(Cast.Maya, new AcceptEvidence("P84", current.Nonce, "presentation")),
            RequestCodes.ChallengeNotCurrent);

        var accepted = Assert.IsType<RequestOutcome.EvidenceRecorded>((await lab.SendAsync(Cast.Daniel,
            new AcceptEvidence("P84", current.Nonce, "presentation"))).Value);
        Assert.Equal((2, "inventory-safe-development"), (accepted.Revision, accepted.Course));
        Assert.Equal(("daniel", 2), (verifier.Seen[^1].Subject, verifier.Seen[^1].Revision));
        Expect.Conflict(await lab.SendAsync(Cast.Daniel, new AcceptEvidence("P84", current.Nonce, "presentation")),
            RequestCodes.ChallengeNotCurrent);

        var facts = await Reader.CheckStartAsync("inventory", "P84", 2, StoreHarness.Token);
        Assert.Equal((false, true, true), (facts!.Approved, facts.Contractor, facts.TrainingCurrent));
    }

    [Fact]
    public async Task Internal_training_needs_a_verifier_an_approved_staff_case_and_an_assignment()
    {
        await Pending(Cast.Maya, "P12");
        Expect.Denied(await lab.SendAsync(Cast.Maya, new RecordTrainingCompletion("P12")), "policy-denied");
        Expect.Conflict(await lab.SendAsync(Cast.Oliver, new RecordTrainingCompletion("P12")),
            RequestCodes.TrainingNotOpen);

        await lab.SendAsync(Cast.Priya, new ApproveRequest("P12", 1));
        assignments.Assigned = false;
        Expect.Conflict(await lab.SendAsync(Cast.Oliver, new RecordTrainingCompletion("P12")),
            RequestCodes.TrainingNotAssigned);
        Assert.False((await Reader.CheckStartAsync("inventory", "P12", 1, StoreHarness.Token))!.TrainingCurrent);

        assignments.Assigned = true;
        Assert.Equal("P12", Source(await lab.SendAsync(Cast.Oliver, new RecordTrainingCompletion("P12"))).Id);
        // A workload holding the trainer role may record it too; repeating it while evidence is current is harmless.
        Assert.Equal("P12", Source(await lab.SendAsync(Cast.LearningSystem, new RecordTrainingCompletion("P12"))).Id);
        Expect.Denied(await lab.SendAsync(Cast.Assistant, new RecordTrainingCompletion("P12")), "caller-kind-not-allowed");
        var facts = await Reader.CheckStartAsync("inventory", "P12", 1, StoreHarness.Token);
        Assert.Equal(new RequestStartFacts(true, "maya", false, false, 3, true), facts);
        Assert.False((await Reader.CheckStartAsync("inventory", "P12", 0, StoreHarness.Token))!.Approved);
        Assert.Null(await Reader.CheckStartAsync("inventory", "P99", 1, StoreHarness.Token));

        lab.Time.Advance(TimeSpan.FromHours(1));
        Assert.False((await Reader.CheckStartAsync("inventory", "P12", 1, StoreHarness.Token))!.TrainingCurrent);
    }

    [Fact]
    public async Task The_poller_records_a_learning_system_completion_for_an_assigned_staff_case()
    {
        await Pending(Cast.Maya, "P12");
        await lab.SendAsync(Cast.Priya, new ApproveRequest("P12", 1));
        await Pending(Cast.Daniel, "P84");
        await lab.SendAsync(Cast.Priya, new ApproveRequest("P84", 1));
        var poller = ActivatorUtilities.CreateInstance<TrainingCompletionPoller>(lab.Services);

        await poller.PollOnceAsync(StoreHarness.Token);

        Assert.Equal([new TrainingCheck("inventory", "P12", "maya", 1)], course.Checked);
        Assert.True((await Reader.CheckStartAsync("inventory", "P12", 1, StoreHarness.Token))!.TrainingCurrent);
        await poller.PollOnceAsync(StoreHarness.Token);
        Assert.Single(course.Checked);
    }

    [Fact]
    public async Task The_host_operations_compose_the_snapshot_with_grant_and_training_state()
    {
        await using var scope = lab.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<ICallerContextAccessor>().Set(Cast.Maya);
        var operations = scope.ServiceProvider.GetRequiredService<RequestsOperations>();

        var created = await operations.SubmitAsync("P12", "Database.", new RequestCandidate(null, "rules fallback", "None."),
            StoreHarness.Token);
        Assert.Equal((201, "awaiting-terms", "priya"), (created.Status, created.Case!.State, created.Case.AssignedReviewer));
        var refused = await operations.ConfirmTermsAsync("P12", 0, 9, false, StoreHarness.Token);
        Assert.Equal((400, RequestCodes.OutsideCatalogue), (refused.Status, refused.Reason));
        Assert.NotNull(refused.Detail);
        Assert.Equal(200, (await operations.SetDelegationAsync("P12", "assistant", true, StoreHarness.Token)).Status);
        var read = await operations.ReadAsync("P12", "assistant", StoreHarness.Token);
        Assert.Equal((true, false), (read.Case!.AgentGrant, read.Case.TrainingCurrent));
        Assert.Equal(["P12"], (await operations.ListAsync(null, StoreHarness.Token)).Cases.Select(item => item.Id));
    }

    private IRequestsReader Reader => lab.Services.GetRequiredService<IRequestsReader>();

    private async Task Pending(RoleCaller requester, string id)
    {
        Source(await lab.SendAsync(requester, new SubmitRequest(id, "Database.")));
        Source(await lab.SendAsync(requester, new ConfirmTerms(id, 0, 3)));
    }

    private async Task<IReadOnlyList<string>> Listed(RoleCaller caller) =>
        Assert.IsType<RequestOutcome.Listed>((await lab.QueryAsync(caller, new ListRequests())).Value).Cases
            .Select(item => item.Id).Order(StringComparer.Ordinal).ToList();

    private static RequestCase Source(DispatchResult<RequestOutcome> result)
    {
        Assert.True(result.IsSuccess, $"Dispatch failed: {result.Problem?.Code}");
        return Assert.IsType<RequestOutcome.Saved>(result.Value).Source!;
    }

    private static Persistence.EvidenceChallenge Challenge(DispatchResult<RequestOutcome> result) =>
        Assert.IsType<RequestOutcome.Challenged>(result.Value).Challenge;
}
