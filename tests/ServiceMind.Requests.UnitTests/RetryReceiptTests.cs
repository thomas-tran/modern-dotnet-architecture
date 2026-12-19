using ServiceMind.Requests.Features;

namespace ServiceMind.Requests.UnitTests;

/// <summary>Chapter 11: a retry with the same Idempotency-Key after a lost reply returns the original decision.</summary>
public sealed class RetryReceiptTests : IDisposable
{
    private readonly StoreHarness lab = new(receiptRetention: TimeSpan.FromHours(1));

    [Fact]
    public async Task A_retry_with_the_same_key_returns_the_same_decision_instead_of_a_conflict()
    {
        var approved = await lab.Approved(retryKey: "approve-r42");

        var retried = Expect.Saved(await lab.Approve(Actors.Priya, 2, "approve-r42"));

        Assert.Equal(approved, retried);
        Assert.Single(lab.Database.Decisions("R42"));
        Assert.Equal(2, lab.Database.Outbox("R42").Count);
        var receipt = Assert.Single(lab.Database.Receipts("R42"));
        Assert.Equal(new ReceiptRow("priya", "approve-r42", "R42", approved.DecisionId!,
            "2026-12-19T09:30:00.0000000Z", "2026-12-19T10:30:00.0000000Z"), receipt);
    }

    [Fact]
    public async Task A_retry_after_cancellation_still_returns_the_committed_approval()
    {
        var approved = await lab.Approved(retryKey: "approve-r42");
        Expect.Saved(await lab.Cancel(Actors.Maya, 2));

        Assert.Equal(approved, Expect.Saved(await lab.Approve(Actors.Priya, 2, "approve-r42")));
    }

    [Fact]
    public async Task Reusing_the_key_for_another_revision_is_refused()
    {
        await lab.Approved(retryKey: "approve-r42");

        Expect.Conflict(await lab.Approve(Actors.Priya, 1, "approve-r42"), RequestCodes.RetryKeyReused);

        Assert.Single(lab.Database.Decisions("R42"));
    }

    [Fact]
    public async Task Reusing_the_key_for_another_case_is_refused_and_saves_nothing()
    {
        await lab.Approved(retryKey: "approve-r42");
        Expect.Saved(await lab.Submit(Actors.Maya, "R43", "Another database."), created: true);
        Expect.Saved(await lab.Confirm(Actors.Maya, 0, 2, "R43"));

        Expect.Conflict(await lab.Approve(Actors.Priya, 1, "approve-r42", "R43"), RequestCodes.RetryKeyReused);

        Assert.Equal("pending-review", (await lab.ReadSaved("R43")).State);
        Assert.Empty(lab.Database.Decisions("R43"));
        Assert.Empty(lab.Database.Outbox("R43"));
    }

    [Fact]
    public async Task A_different_key_for_the_same_approval_conflicts()
    {
        await lab.Approved(retryKey: "approve-r42");

        Expect.Changed(await lab.Approve(Actors.Priya, 2, "approve-r42-again"));
    }

    [Fact]
    public async Task The_receipt_is_scoped_to_the_reviewer_and_checked_after_access()
    {
        await lab.Approved(retryKey: "approve-r42");

        // Priya's identity in another tenant cannot see R42, so the key reveals nothing.
        Expect.Hidden(await lab.Approve(Actors.OtherReviewer, 2, "approve-r42"));
    }

    [Fact]
    public async Task An_expired_receipt_no_longer_answers_the_retry()
    {
        await lab.Approved(retryKey: "approve-r42");
        lab.Time.Advance(TimeSpan.FromHours(1));

        Expect.Changed(await lab.Approve(Actors.Priya, 2, "approve-r42"));
    }

    [Fact]
    public async Task A_receipt_answers_until_it_expires()
    {
        var approved = await lab.Approved(retryKey: "approve-r42");
        lab.Time.Advance(TimeSpan.FromMinutes(59));

        Assert.Equal(approved, Expect.Saved(await lab.Approve(Actors.Priya, 2, "approve-r42")));
    }

    [Fact]
    public async Task A_failed_first_attempt_leaves_no_receipt_and_the_retry_approves()
    {
        await lab.Pending(7, 3);
        lab.Database.Execute("""
            CREATE TRIGGER refuse_receipt BEFORE INSERT ON approval_receipts
            BEGIN SELECT RAISE(ABORT, 'receipt unavailable'); END;
            """);
        Assert.False((await lab.Approve(Actors.Priya, 2, "approve-r42")).IsSuccess);
        Assert.Empty(lab.Database.Decisions("R42"));
        Assert.Empty(lab.Database.Outbox("R42"));
        lab.Database.Execute("DROP TRIGGER refuse_receipt;");

        var approved = Expect.Saved(await lab.Approve(Actors.Priya, 2, "approve-r42"));

        Assert.Equal(approved.DecisionId, Assert.Single(lab.Database.Receipts("R42")).DecisionId);
    }

    [Theory]
    [InlineData("")]
    [InlineData("approve r42")]
    [InlineData("approve/r42")]
    public async Task A_malformed_key_is_refused_before_anything_is_read(string key)
    {
        await lab.Pending(7, 3);

        Expect.Invalid(await lab.Approve(Actors.Priya, 2, key), RequestCodes.InvalidRetryKey);

        Assert.Empty(lab.Database.Decisions("R42"));
    }

    public void Dispose() => lab.Dispose();
}
