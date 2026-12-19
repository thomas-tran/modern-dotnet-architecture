namespace ServiceMind.Requests.UnitTests;

public sealed class CancellationTests : IDisposable
{
    private readonly StoreHarness lab = new();

    [Fact]
    public async Task Cancellation_after_approval_keeps_the_decision_and_stages_CancelOperation()
    {
        var approved = await lab.Approved();
        lab.Time.Advance(TimeSpan.FromMinutes(5));

        var cancelled = Expect.Saved(await lab.Cancel(Actors.Maya, approved.Revision));

        Assert.Equal(approved with { State = "cancelled" }, cancelled);
        Assert.Equal(cancelled, await lab.ReadSaved());
        var decision = Assert.Single(lab.Database.Decisions("R42"));
        Assert.Equal((approved.DecisionId, approved.OperationId), (decision.DecisionId, decision.OperationId));

        var outbox = lab.Database.Outbox("R42");
        Assert.Equal(["requests.fulfil-request", "requests.request-approved", "requests.cancel-operation"],
            outbox.Select(message => message.MessageType));
        Assert.Equal("fulfilment", outbox[2].Destination);
        var instruction = outbox[2].Payload;
        Assert.Equal("R42", instruction.GetProperty("requestId").GetString());
        Assert.Equal(2, instruction.GetProperty("revision").GetInt32());
        Assert.Equal(decision.OperationId, instruction.GetProperty("operationId").GetString());
        Assert.Equal(lab.Time.GetUtcNow(), instruction.GetProperty("cancelledAt").GetDateTimeOffset());
    }

    [Fact]
    public async Task Repeated_cancellation_returns_the_cancelled_case_without_staging_again()
    {
        var approved = await lab.Approved();
        var cancelled = Expect.Saved(await lab.Cancel(Actors.Maya, approved.Revision));

        Assert.Equal(cancelled, Expect.Saved(await lab.Cancel(Actors.Maya, approved.Revision)));
        Assert.Single(lab.Database.Outbox("R42"), message => message.MessageType == "requests.cancel-operation");
    }

    [Fact]
    public async Task Cancellation_before_approval_stages_nothing()
    {
        var pending = await lab.Pending(7);

        var cancelled = Expect.Saved(await lab.Cancel(Actors.Maya, pending.Revision));

        Assert.Equal(pending with { State = "cancelled" }, cancelled);
        Assert.Empty(lab.Database.Decisions("R42"));
        Assert.Empty(lab.Database.Outbox("R42"));
    }

    [Fact]
    public async Task Cancellation_against_a_stale_revision_conflicts()
    {
        var approved = await lab.Approved();

        Expect.Changed(await lab.Cancel(Actors.Maya, 1));

        Assert.Equal(approved, await lab.ReadSaved());
        Assert.Equal(2, lab.Database.Outbox("R42").Count);
    }

    [Theory]
    [InlineData("priya")]
    [InlineData("other-reviewer")]
    public async Task Cancellation_by_anyone_but_the_requester_is_hidden(string actor)
    {
        var approved = await lab.Approved();

        Expect.Hidden(await lab.Cancel(actor == "priya" ? Actors.Priya : Actors.OtherReviewer, approved.Revision));

        Assert.Equal(approved, await lab.ReadSaved());
        Assert.Equal(2, lab.Database.Outbox("R42").Count);
    }

    public void Dispose() => lab.Dispose();
}
