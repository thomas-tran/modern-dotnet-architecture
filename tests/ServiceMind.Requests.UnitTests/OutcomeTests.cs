using Microsoft.Extensions.DependencyInjection;
using ServiceMind.Fulfilment.Contracts;
using ServiceMind.Requests.Contracts;
using Sinew;

namespace ServiceMind.Requests.UnitTests;

/// <summary>
/// The <c>requests</c> consumer of Fulfilment's resource outcomes: guarded readiness, the release of resources Requests
/// cannot accept, the targeted release a cancellation stages and the audit of confirmed releases. Each delivery runs as
/// the demonstration relay runs it, through the handler the module registers, over a temporary SQLite file.
/// </summary>
public sealed class OutcomeTests : IDisposable
{
    private readonly StoreHarness lab = new();

    private static readonly TestCaller Consumer = new(CallerKind.Workload, "inventory", null, "consumer:requests");

    private static ResourceProvisionedV1 Provisioned(string task, bool attributable = true, int revision = 2) =>
        new("R42", revision, "op-" + task, task, task + "-ref", attributable);

    private static IEnumerable<ResourceProvisionedV1> AllTasks() =>
        OnboardingTasks.Required.Select(task => Provisioned(task, attributable: task is "database" or "tools"));

    private async Task DeliverAsync<T>(T message, ICallerContext? caller = null) where T : IEvent
    {
        await using var scope = lab.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<ICallerContextAccessor>().Set(caller ?? Consumer);
        await scope.ServiceProvider.GetRequiredService<IEventHandler<T>>().HandleAsync(message, StoreHarness.Token);
    }

    private async Task<string> StateAsync() => (await lab.ReadSaved()).State;

    private void TrainingCurrent() =>
        lab.Database.RecordEvidence("R42", 2, "maya", lab.Time.GetUtcNow(), lab.Time.GetUtcNow().AddHours(1));

    private IReadOnlyList<(string MessageType, string MessageId)> Releases() =>
        [.. lab.Database.MessageIds("R42").Where(message => message.MessageType == "requests.release-resource")];

    [Fact]
    public async Task An_outcome_for_the_approved_revision_is_accepted_without_making_the_case_ready_alone()
    {
        await lab.Approved();

        await DeliverAsync(Provisioned("database"));

        var outcome = Assert.Single(lab.Database.Outcomes("R42"));
        Assert.Equal(new OutcomeRow("op-database", "database", "database-ref", true, true, null, null, 2), outcome);
        Assert.Equal("approved", await StateAsync());
        Assert.Empty(Releases());
    }

    [Fact]
    public async Task The_case_becomes_ready_only_when_every_required_task_has_an_accepted_outcome()
    {
        await lab.Approved();
        TrainingCurrent();
        var outcomes = AllTasks().ToArray();

        foreach (var outcome in outcomes[..^1])
            await DeliverAsync(outcome);
        Assert.Equal("approved", await StateAsync());

        await DeliverAsync(outcomes[^1]);
        Assert.Equal("ready", await StateAsync());
        Assert.All(lab.Database.Outcomes("R42"), item => Assert.True(item.Accepted));
        Assert.Empty(Releases());
    }

    [Fact]
    public async Task An_outcome_after_cancellation_won_is_recorded_and_its_resource_released()
    {
        var approved = await lab.Approved();
        Expect.Saved(await lab.Cancel(Actors.Maya, approved.Revision));

        await DeliverAsync(Provisioned("database"));

        Assert.Equal(new OutcomeRow("op-database", "database", "database-ref", true, false, "cancelled",
            "release-op-database", 2), Assert.Single(lab.Database.Outcomes("R42")));
        Assert.Equal([("requests.release-resource", "release-op-database")], Releases());
        var release = lab.Database.Outbox("R42")[^1];
        Assert.Equal("fulfilment", release.Destination);
        Assert.Equal("op-database", release.Payload.GetProperty("operationId").GetString());
        Assert.Equal("database-ref", release.Payload.GetProperty("reference").GetString());
        Assert.Equal("release-op-database", release.Payload.GetProperty("releaseKey").GetString());
        Assert.Equal("cancelled", await StateAsync());
    }

    [Fact]
    public async Task An_outcome_for_a_superseded_revision_is_released_and_changes_nothing_else()
    {
        await lab.Approved();
        TrainingCurrent();

        await DeliverAsync(Provisioned("tools", revision: 1));

        var outcome = Assert.Single(lab.Database.Outcomes("R42"));
        Assert.Equal((false, "superseded", "release-op-tools"), (outcome.Accepted, outcome.Reason, outcome.ReleaseKey));
        Assert.Equal([("requests.release-resource", "release-op-tools")], Releases());
        Assert.Equal("approved", await StateAsync());
    }

    [Fact]
    public async Task Expired_evidence_withholds_readiness_releases_the_resource_and_blocks_the_case()
    {
        var approved = await lab.Approved();
        lab.Database.RecordEvidence("R42", 2, "maya", lab.Time.GetUtcNow(), lab.Time.GetUtcNow().AddMinutes(10));
        lab.Time.Advance(TimeSpan.FromMinutes(10));

        await DeliverAsync(Provisioned("workspace"));

        var outcome = Assert.Single(lab.Database.Outcomes("R42"));
        Assert.Equal((false, "evidence-expired", "release-op-workspace"),
            (outcome.Accepted, outcome.Reason, outcome.ReleaseKey));
        Assert.Equal([("requests.release-resource", "release-op-workspace")], Releases());
        Assert.Equal(approved with { State = "blocked" }, await lab.ReadSaved());
        Assert.Single(lab.Database.Decisions("R42"));

        // A blocked case accepts no further outcome, even one that needs no evidence.
        await DeliverAsync(Provisioned("tools"));
        Assert.Equal((false, "evidence-expired"), (lab.Database.Outcomes("R42")[1].Accepted,
            lab.Database.Outcomes("R42")[1].Reason));
        Assert.Equal(2, Releases().Count);
        Assert.Equal("blocked", await StateAsync());
    }

    [Fact]
    public async Task Shared_access_that_cannot_be_accepted_is_recorded_but_never_released()
    {
        await lab.Approved();

        await DeliverAsync(Provisioned("repository", attributable: false));

        var outcome = Assert.Single(lab.Database.Outcomes("R42"));
        Assert.Equal((false, false, "evidence-expired", (string?)null),
            (outcome.Attributable, outcome.Accepted, outcome.Reason, outcome.ReleaseKey));
        Assert.Empty(Releases());
        Assert.Equal("blocked", await StateAsync());
    }

    [Fact]
    public async Task A_repeated_outcome_changes_nothing()
    {
        var approved = await lab.Approved();
        TrainingCurrent();
        await DeliverAsync(Provisioned("database"));
        await DeliverAsync(Provisioned("database"));
        Assert.Single(lab.Database.Outcomes("R42"));

        Expect.Saved(await lab.Cancel(Actors.Maya, approved.Revision));
        await DeliverAsync(Provisioned("tools"));
        await DeliverAsync(Provisioned("tools"));
        await DeliverAsync(Provisioned("database"));

        Assert.Equal(2, lab.Database.Outcomes("R42").Count);
        Assert.Equal([("requests.release-resource", "release-op-database"),
            ("requests.release-resource", "release-op-tools")], Releases());
    }

    [Fact]
    public async Task Cancelling_a_ready_case_releases_each_known_created_resource_once()
    {
        var approved = await lab.Approved();
        TrainingCurrent();
        foreach (var outcome in AllTasks())
            await DeliverAsync(outcome);
        Assert.Equal("ready", await StateAsync());

        var cancelled = Expect.Saved(await lab.Cancel(Actors.Maya, approved.Revision));
        Assert.Equal(approved with { State = "cancelled" }, cancelled);
        Expect.Saved(await lab.Cancel(Actors.Maya, approved.Revision));

        var staged = lab.Database.MessageIds("R42").Select(message => message.MessageType).ToArray();
        Assert.Equal(["requests.fulfil-request", "requests.request-approved", "requests.cancel-operation",
            "requests.release-resource", "requests.release-resource"], staged);
        Assert.Equal([("requests.release-resource", "release-op-database"),
            ("requests.release-resource", "release-op-tools")], Releases());
        Assert.Equal(["release-op-database", "release-op-tools"],
            lab.Database.Outcomes("R42").Where(item => item.Attributable).Select(item => item.ReleaseKey));
        Assert.All(lab.Database.Outcomes("R42").Where(item => !item.Attributable),
            item => Assert.Null(item.ReleaseKey));

        // The release a late outcome would ask for is the same one: no second instruction.
        await DeliverAsync(Provisioned("database"));
        Assert.Equal(2, Releases().Count);
    }

    [Fact]
    public async Task A_resource_Requests_already_asked_to_release_is_not_released_again_on_cancellation()
    {
        var approved = await lab.Approved();
        await DeliverAsync(Provisioned("tools", revision: 1));

        Expect.Saved(await lab.Cancel(Actors.Maya, approved.Revision));

        Assert.Equal([("requests.release-resource", "release-op-tools")], Releases());
    }

    [Fact]
    public async Task A_confirmed_release_is_recorded_once()
    {
        await lab.Approved();
        var released = new ResourceReleasedV1("R42", "op-database", "release-op-database", ReleaseOutcomes.Released);

        await DeliverAsync(released);
        await DeliverAsync(released);

        Assert.Equal([("op-database", "release-op-database", "released")], lab.Database.Releases("R42"));
    }

    [Fact]
    public async Task Outcomes_arrive_only_through_the_requests_consumer()
    {
        await lab.Approved();

        await Assert.ThrowsAsync<InvalidOperationException>(() => DeliverAsync(Provisioned("database"),
            new TestCaller(CallerKind.Workload, "inventory", null, "consumer:fulfilment")));
        await Assert.ThrowsAsync<InvalidOperationException>(() => DeliverAsync(Provisioned("database"), Actors.Maya));
        Assert.Empty(lab.Database.Outcomes("R42"));
    }

    [Fact]
    public async Task A_ready_case_still_counts_as_approved_for_its_own_revision()
    {
        await lab.Approved();
        TrainingCurrent();
        var reader = lab.Services.GetRequiredService<IRequestsReader>();
        foreach (var outcome in AllTasks())
            await DeliverAsync(outcome);

        Assert.True((await reader.CheckStartAsync("inventory", "R42", 2, StoreHarness.Token))!.Approved);
        Assert.False((await reader.CheckStartAsync("inventory", "R42", 1, StoreHarness.Token))!.Approved);
    }

    [Fact]
    public async Task A_contractor_database_needs_current_evidence_too()
    {
        using var contractor = new StoreHarness(register: services =>
            services.AddSingleton<IRequesterProfiles, CastProfiles>());
        var daniel = new TestCaller(CallerKind.User, "inventory", "daniel");
        var pending = Expect.Saved(await contractor.Submit(daniel, "R42", StoreHarness.Ticket), created: true);
        pending = Expect.Saved(await contractor.Confirm(daniel, pending.Revision, 3));
        Expect.Saved(await contractor.Approve(Actors.Priya, pending.Revision));

        await using var scope = contractor.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<ICallerContextAccessor>().Set(Consumer);
        await scope.ServiceProvider.GetRequiredService<IEventHandler<ResourceProvisionedV1>>()
            .HandleAsync(Provisioned("database", revision: pending.Revision), StoreHarness.Token);

        Assert.Equal("evidence-expired", Assert.Single(contractor.Database.Outcomes("R42")).Reason);
        Assert.Equal("blocked", Assert.Single(contractor.Database.Cases("R42")).State);
        var reader = contractor.Services.GetRequiredService<IRequestsReader>();
        Assert.False((await reader.CheckStartAsync("inventory", "R42", pending.Revision, StoreHarness.Token))!.Approved);
    }

    public void Dispose() => lab.Dispose();
}
