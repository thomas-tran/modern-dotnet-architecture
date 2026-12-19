using ServiceMind.Requests.Features;
using Sinew;

namespace ServiceMind.Requests.UnitTests;

public sealed class SubmissionTests : IDisposable
{
    private readonly StoreHarness lab = new();

    [Fact]
    public async Task Submit_creates_a_case_awaiting_terms_at_revision_zero()
    {
        var created = Expect.Saved(await lab.Submit(Actors.Maya, "R42", StoreHarness.Ticket), created: true);

        Assert.Equal(new CaseView("R42", StoreHarness.Ticket, "awaiting-terms", 0, null, null, null), created);
        Assert.Equal(created, await lab.ReadSaved());
        Assert.Equal([("inventory", "maya", "awaiting-terms")], lab.Database.Cases("R42"));
    }

    [Fact]
    public async Task Submit_with_the_same_ticket_returns_the_saved_case()
    {
        var created = Expect.Saved(await lab.Submit(Actors.Maya, "R42", StoreHarness.Ticket), created: true);

        var repeated = Expect.Saved(await lab.Submit(Actors.Maya, "R42", StoreHarness.Ticket));

        Assert.Equal(created, repeated);
        Assert.Single(lab.Database.Cases("R42"));
    }

    [Fact]
    public async Task Submit_with_the_same_ticket_after_terms_returns_the_current_revision()
    {
        var pending = await lab.Pending(7);

        Assert.Equal(pending, Expect.Saved(await lab.Submit(Actors.Maya, "R42", StoreHarness.Ticket)));
    }

    [Fact]
    public async Task Submit_with_a_changed_ticket_under_the_same_id_conflicts()
    {
        await lab.Pending();

        Expect.Changed(await lab.Submit(Actors.Maya, "R42", "A different request."));

        Assert.Equal(StoreHarness.Ticket, (await lab.ReadSaved()).Ticket);
    }

    [Fact]
    public async Task Submit_by_another_user_under_a_taken_id_is_hidden()
    {
        await lab.Pending();

        Expect.Hidden(await lab.Submit(Actors.Priya, "R42", StoreHarness.Ticket));

        Assert.Equal([("inventory", "maya", "awaiting-terms")], lab.Database.Cases("R42"));
    }

    [Fact]
    public async Task Submit_in_another_tenant_keeps_a_separate_case_under_the_same_id()
    {
        await lab.Pending(7);

        Expect.Saved(await lab.Submit(Actors.OtherReviewer, "R42", "Another tenant's request."), created: true);

        Assert.Equal(
            [("inventory", "maya", "pending-review"), ("other", "priya", "awaiting-terms")],
            lab.Database.Cases("R42"));
        Assert.Equal(StoreHarness.Ticket, (await lab.ReadSaved()).Ticket);
    }

    [Theory]
    [InlineData(null, "Database.")]
    [InlineData("", "Database.")]
    [InlineData("R 42", "Database.")]
    [InlineData("R_42", "Database.")]
    [InlineData("R4é", "Database.")]
    [InlineData("R42", null)]
    [InlineData("R42", "   ")]
    public async Task Invalid_intake_is_refused_and_saves_nothing(string? id, string? ticket)
    {
        Expect.Invalid(await lab.Submit(Actors.Maya, id, ticket), RequestCodes.InvalidIntake);

        Assert.Empty(lab.Database.Cases("R42"));
    }

    [Fact]
    public async Task An_agent_is_refused_by_its_caller_kind_before_intake_is_validated()
    {
        Expect.Denied(await lab.Submit(Actors.Assistant, "", ""), "caller-kind-not-allowed");
    }

    [Theory]
    [InlineData("maya")]
    [InlineData("priya")]
    public async Task Read_returns_the_case_to_the_requester_and_the_assigned_reviewer(string actor)
    {
        var pending = await lab.Pending(7);
        var caller = actor == "maya" ? Actors.Maya : Actors.Priya;

        Assert.Equal(pending, Expect.Saved(await lab.Read(caller)));
    }

    [Fact]
    public async Task Read_hides_the_case_from_another_tenant()
    {
        await lab.Pending(7);

        Expect.Hidden(await lab.Read(Actors.OtherReviewer));
    }

    [Fact]
    public async Task Read_hides_the_case_from_a_colleague_who_is_neither_requester_nor_reviewer()
    {
        await lab.Pending(7);

        Expect.Hidden(await lab.Read(Actors.Sam));
    }

    [Fact]
    public async Task Read_hides_the_case_from_a_reviewer_by_role_without_a_grant_for_the_tenant()
    {
        await lab.Pending(7);

        Expect.Hidden(await lab.Read(Actors.Ravi));
    }

    [Fact]
    public async Task A_grant_in_one_tenant_reveals_nothing_in_another()
    {
        // Priya reviews Inventory. Her identity in the other tenant holds the role but no grant there.
        var olga = new TestCaller(CallerKind.User, "other", "olga");
        Expect.Saved(await lab.Submit(olga, "R7", "Another tenant's database."), created: true);

        Expect.Hidden(await lab.Read(Actors.OtherReviewer, "R7"));
        Expect.Hidden(await lab.Read(Actors.Priya, "R7"));
        Assert.Equal("R7", Expect.Saved(await lab.Read(olga, "R7")).Id);
    }

    [Fact]
    public async Task Read_of_an_unknown_case_is_hidden()
    {
        Expect.Hidden(await lab.Read(Actors.Maya, "R404"));
    }

    public void Dispose() => lab.Dispose();
}
