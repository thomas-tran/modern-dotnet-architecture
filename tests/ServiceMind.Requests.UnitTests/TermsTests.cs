using ServiceMind.Requests.Features;

namespace ServiceMind.Requests.UnitTests;

public sealed class TermsTests : IDisposable
{
    private readonly StoreHarness lab = new();

    [Fact]
    public async Task Confirming_terms_saves_revision_one_pending_review()
    {
        await lab.Pending();

        var confirmed = Expect.Saved(await lab.Confirm(Actors.Maya, 0, 7));

        Assert.Equal(new CaseView("R42", StoreHarness.Ticket, "pending-review", 1, 7, null, null), confirmed);
        Assert.Equal(confirmed, await lab.ReadSaved());
        Assert.Equal([(1, "database.dev", 7)], lab.Database.Revisions("R42"));
    }

    [Fact]
    public async Task Changing_terms_while_pending_saves_the_next_revision_and_keeps_the_history()
    {
        await lab.Pending(7);

        var changed = Expect.Saved(await lab.Confirm(Actors.Maya, 1, 3));

        Assert.Equal((2, 3), (changed.Revision, changed.Days));
        Assert.Equal([(1, "database.dev", 7), (2, "database.dev", 3)], lab.Database.Revisions("R42"));
    }

    [Fact]
    public async Task Confirming_identical_terms_keeps_the_revision()
    {
        var pending = await lab.Pending(7, 3);

        Assert.Equal(pending, Expect.Saved(await lab.Confirm(Actors.Maya, 2, 3)));
        Assert.Equal(2, lab.Database.Revisions("R42").Count);
    }

    [Fact]
    public async Task Terms_against_a_stale_revision_conflict()
    {
        await lab.Pending(7);

        Expect.Changed(await lab.Confirm(Actors.Maya, 0, 3));

        var current = await lab.ReadSaved();
        Assert.Equal((1, 7), (current.Revision, current.Days));
        Assert.Single(lab.Database.Revisions("R42"));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(8)]
    [InlineData(-1)]
    [InlineData(int.MaxValue)]
    public async Task Terms_outside_the_catalogue_are_refused(int days)
    {
        await lab.Pending();

        Expect.Invalid(await lab.Confirm(Actors.Maya, 0, days), RequestCodes.OutsideCatalogue);

        Assert.Equal("awaiting-terms", (await lab.ReadSaved()).State);
        Assert.Empty(lab.Database.Revisions("R42"));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(7)]
    public async Task Terms_at_the_catalogue_limits_are_accepted(int days)
    {
        await lab.Pending();

        Assert.Equal(days, Expect.Saved(await lab.Confirm(Actors.Maya, 0, days)).Days);
    }

    [Theory]
    [InlineData("priya", 7)]
    [InlineData("priya", 8)]
    [InlineData("other-reviewer", 7)]
    public async Task Terms_from_anyone_but_the_requester_are_hidden_before_the_duration_is_checked(string actor,
        int days)
    {
        await lab.Pending();

        Expect.Hidden(await lab.Confirm(actor == "priya" ? Actors.Priya : Actors.OtherReviewer, 0, days));

        Assert.Empty(lab.Database.Revisions("R42"));
    }

    [Fact]
    public async Task Terms_cannot_change_after_approval()
    {
        var approved = await lab.Approved();

        Expect.Changed(await lab.Confirm(Actors.Maya, approved.Revision, 5));

        Assert.Equal(approved, await lab.ReadSaved());
    }

    [Fact]
    public async Task Terms_cannot_change_after_cancellation()
    {
        var pending = await lab.Pending(7);
        Expect.Saved(await lab.Cancel(Actors.Maya, pending.Revision));

        Expect.Changed(await lab.Confirm(Actors.Maya, pending.Revision, 5));

        Assert.Equal("cancelled", (await lab.ReadSaved()).State);
    }

    public void Dispose() => lab.Dispose();
}
