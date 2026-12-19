using Microsoft.Extensions.DependencyInjection;
using ServiceMind.Requests.Features;
using Sinew;

namespace ServiceMind.Requests.UnitTests;

public sealed class ApprovalTests : IDisposable
{
    private readonly StoreHarness lab = new();

    [Fact]
    public async Task Approval_saves_one_decision_for_the_current_revision_at_the_clock_time()
    {
        await lab.Pending(7, 3);

        var approved = Expect.Saved(await lab.Approve(Actors.Priya, 2));

        Assert.Equal(("approved", 2, 3), (approved.State, approved.Revision, approved.Days));
        Expect.Identifier(approved.DecisionId);
        Expect.Identifier(approved.OperationId);
        Assert.NotEqual(approved.DecisionId, approved.OperationId);
        var decision = Assert.Single(lab.Database.Decisions("R42"));
        Assert.Equal(new DecisionRow("inventory", "R42", 2, approved.DecisionId!, "priya", approved.OperationId!,
            "2026-12-19T09:30:00.0000000Z"), decision);
        Assert.Equal(approved, await lab.ReadSaved());
    }

    [Fact]
    public async Task Approval_stages_FulfilRequest_and_RequestApproved_beside_the_decision()
    {
        await lab.Pending(7, 3);

        var approved = Expect.Saved(await lab.Approve(Actors.Priya, 2));

        var outbox = lab.Database.Outbox("R42");
        Assert.Equal(
            [("requests.fulfil-request", 1, "fulfilment"), ("requests.request-approved", 1, "approvals")],
            outbox.Select(message => (message.MessageType, message.Version, message.Destination)));
        Assert.All(outbox, message =>
        {
            Assert.Equal("inventory", message.Tenant);
            Assert.Equal("inventory", message.Envelope.GetProperty("tenant").GetString());
            Assert.Equal("R42", message.Envelope.GetProperty("correlationid").GetString());
            Assert.Equal(approved.DecisionId, message.Envelope.GetProperty("causationid").GetString());
        });

        var fulfil = outbox[0].Payload;
        Assert.Equal("R42", fulfil.GetProperty("requestId").GetString());
        Assert.Equal(2, fulfil.GetProperty("revision").GetInt32());
        Assert.Equal(approved.OperationId, fulfil.GetProperty("operationId").GetString());
        Assert.Equal("database.dev", fulfil.GetProperty("service").GetString());
        Assert.Equal(3, fulfil.GetProperty("days").GetInt32());

        var fact = outbox[1].Payload;
        Assert.Equal("R42", fact.GetProperty("requestId").GetString());
        Assert.Equal(2, fact.GetProperty("revision").GetInt32());
        Assert.Equal(approved.DecisionId, fact.GetProperty("decisionId").GetString());
        Assert.Equal(lab.Time.GetUtcNow(), fact.GetProperty("decidedAt").GetDateTimeOffset());
    }

    [Fact]
    public async Task Approval_commits_nothing_when_staging_RequestApproved_fails()
    {
        await lab.Pending(7, 3);
        // The second staged message fails, after the state change, the decision and FulfilRequest.
        lab.Database.Execute("""
            CREATE TRIGGER refuse_approval_fact BEFORE INSERT ON outbox
            WHEN NEW.message_type = 'requests.request-approved'
            BEGIN SELECT RAISE(ABORT, 'outbox unavailable'); END;
            """);

        var failure = await lab.Approve(Actors.Priya, 2);

        Assert.Equal(FailureKind.Error, failure.Failure);
        var current = await lab.ReadSaved();
        Assert.Equal(("pending-review", 2), (current.State, current.Revision));
        Assert.Null(current.DecisionId);
        Assert.Empty(lab.Database.Decisions("R42"));
        Assert.Empty(lab.Database.Outbox("R42"));
    }

    [Fact]
    public async Task Approval_of_a_stale_revision_conflicts()
    {
        await lab.Pending(7, 3);

        Expect.Changed(await lab.Approve(Actors.Priya, 1));

        Assert.Equal("pending-review", (await lab.ReadSaved()).State);
        Assert.Empty(lab.Database.Decisions("R42"));
        Assert.Empty(lab.Database.Outbox("R42"));
    }

    [Fact]
    public async Task Approval_before_any_terms_conflicts()
    {
        await lab.Pending();

        Expect.Changed(await lab.Approve(Actors.Priya, 0));

        Assert.Equal("awaiting-terms", (await lab.ReadSaved()).State);
        Assert.Empty(lab.Database.Decisions("R42"));
    }

    [Fact]
    public async Task Repeated_approval_without_a_retry_key_conflicts_and_keeps_the_first_decision()
    {
        var approved = await lab.Approved();

        Expect.Changed(await lab.Approve(Actors.Priya, 2));

        Assert.Equal(approved, await lab.ReadSaved());
        Assert.Equal(approved.DecisionId, Assert.Single(lab.Database.Decisions("R42")).DecisionId);
        Assert.Equal(2, lab.Database.Outbox("R42").Count);
    }

    [Fact]
    public async Task Competing_approvals_commit_exactly_one_decision()
    {
        await lab.Pending(7, 3);
        using var start = new Barrier(2);

        async Task<DispatchResult<RequestOutcome>> Approve()
        {
            start.SignalAndWait(StoreHarness.Token);
            return await lab.Approve(Actors.Priya, 2);
        }

        var results = await Task.WhenAll(Task.Run(Approve, StoreHarness.Token), Task.Run(Approve, StoreHarness.Token));

        var winner = Assert.Single(results, result => result.Value is RequestOutcome.Saved);
        Expect.Changed(Assert.Single(results, result => result.Value is not RequestOutcome.Saved));
        Assert.Equal(Expect.Saved(winner).DecisionId, Assert.Single(lab.Database.Decisions("R42")).DecisionId);
        Assert.Equal(2, lab.Database.Outbox("R42").Count);
    }

    [Fact]
    public async Task Self_approval_is_refused_even_for_the_reviewer()
    {
        var submitted = Expect.Saved(await lab.Submit(Actors.Priya, "R-self", "Database."), created: true);
        var pending = Expect.Saved(await lab.Confirm(Actors.Priya, submitted.Revision, 3, "R-self"));

        Expect.Forbidden(await lab.Approve(Actors.Priya, pending.Revision, id: "R-self"), RequestCodes.SelfApproval);

        Assert.Equal("pending-review", Expect.Saved(await lab.Read(Actors.Priya, "R-self")).State);
        Assert.Empty(lab.Database.Decisions("R-self"));
        Assert.Empty(lab.Database.Outbox("R-self"));
    }

    [Fact]
    public async Task Self_approval_is_refused_before_the_revision_is_checked()
    {
        var submitted = Expect.Saved(await lab.Submit(Actors.Priya, "R-self", "Database."), created: true);
        Expect.Saved(await lab.Confirm(Actors.Priya, submitted.Revision, 3, "R-self"));

        Expect.Forbidden(await lab.Approve(Actors.Priya, 0, id: "R-self"), RequestCodes.SelfApproval);
    }

    [Fact]
    public async Task The_requester_without_the_reviewer_role_is_denied_by_the_review_policy()
    {
        await lab.Pending(7, 3);

        Expect.Denied(await lab.Approve(Actors.Maya, 2), "policy-denied");

        Assert.Empty(lab.Database.Decisions("R42"));
    }

    [Fact]
    public async Task An_agent_is_denied_by_its_caller_kind_before_the_handler_runs()
    {
        await lab.Pending(7, 3);

        Expect.Denied(await lab.Approve(Actors.Assistant, 2), "caller-kind-not-allowed");

        Assert.Empty(lab.Database.Decisions("R42"));
    }

    [Fact]
    public async Task The_handler_still_refuses_an_agent_that_reaches_it()
    {
        await lab.Pending(7, 3);
        await using var scope = lab.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<ICallerContextAccessor>().Set(Actors.Assistant with
        {
            UserId = null,
            ServiceId = "priya"
        });
        var handler = ActivatorUtilities.CreateInstance<ApproveRequestHandler>(scope.ServiceProvider);

        var outcome = await handler.HandleAsync(new ApproveRequest("R42", 2), StoreHarness.Token);

        Assert.Equal(RequestCodes.HumanReviewerRequired, Assert.IsType<RequestOutcome.Forbidden>(outcome).Code);
        Assert.Empty(lab.Database.Decisions("R42"));
    }

    [Fact]
    public async Task Approval_from_another_tenant_is_hidden()
    {
        await lab.Pending(7, 3);

        Expect.Hidden(await lab.Approve(Actors.OtherReviewer, 2));

        Assert.Equal("pending-review", (await lab.ReadSaved()).State);
        Assert.Empty(lab.Database.Decisions("R42"));
        Assert.Empty(lab.Database.Outbox("R42"));
    }

    [Fact]
    public async Task Approval_by_a_reviewer_without_a_grant_for_the_tenant_is_hidden()
    {
        await lab.Pending(7, 3);

        Expect.Hidden(await lab.Approve(Actors.Ravi, 2));

        Assert.Empty(lab.Database.Decisions("R42"));
    }

    [Fact]
    public async Task Approval_of_an_unknown_case_is_hidden()
    {
        Expect.Hidden(await lab.Approve(Actors.Priya, 1, id: "R404"));
    }

    [Fact]
    public async Task Approval_after_cancellation_conflicts()
    {
        var pending = await lab.Pending(7);
        Expect.Saved(await lab.Cancel(Actors.Maya, pending.Revision));

        Expect.Changed(await lab.Approve(Actors.Priya, pending.Revision));

        Assert.Empty(lab.Database.Decisions("R42"));
        Assert.Empty(lab.Database.Outbox("R42"));
    }

    public void Dispose() => lab.Dispose();
}
