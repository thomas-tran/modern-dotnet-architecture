using ServiceMind.Requests.Domain;

namespace ServiceMind.Requests.UnitTests.Domain;

/// <summary>Intake, terms and cancellation rules, with no storage.</summary>
public sealed class CaseLifecycleTests
{
    private static readonly RequestCase Awaiting =
        new("inventory", "R42", "maya", "Database.", CaseStates.AwaitingTerms, 0, null, null, null);

    private static readonly RequestCase Pending = Awaiting with { State = CaseStates.PendingReview, Revision = 2, Days = 3 };

    private static readonly RequestCase Approved = Pending with
    {
        State = CaseStates.Approved,
        DecisionId = "d4",
        OperationId = "o7"
    };

    public static TheoryData<string?, string?> InvalidIntake =>
    [
        (null, "Database."),
        ("", "Database."),
        ("R 42", "Database."),
        ("R_42", "Database."),
        ("R42/1", "Database."),
        ("R4é", "Database."),
        (new string('a', 65), "Database."),
        ("R42", null),
        ("R42", ""),
        ("R42", "   "),
        ("R42", new string('t', 1001))
    ];

    [Theory]
    [MemberData(nameof(InvalidIntake))]
    public void Invalid_intake_is_refused_first(string? id, string? ticket)
    {
        Assert.Equal(IntakeVerdict.Invalid, CaseLifecycle.Submit("maya", id, ticket, Awaiting));
    }

    [Fact]
    public void Intake_at_the_size_limits_is_valid()
    {
        Assert.True(CaseLifecycle.IsValidIntake(new string('A', 63) + "-", new string('t', 1000)));
    }

    [Fact]
    public void Intake_creates_repeats_conflicts_or_hides()
    {
        Assert.Equal(IntakeVerdict.Create, CaseLifecycle.Submit("maya", "R42", "Database.", null));
        Assert.Equal(IntakeVerdict.Repeat, CaseLifecycle.Submit("maya", "R42", "Database.", Pending));
        Assert.Equal(IntakeVerdict.Changed, CaseLifecycle.Submit("maya", "R42", "Something else.", Pending));
        Assert.Equal(IntakeVerdict.Hidden, CaseLifecycle.Submit("priya", "R42", "Database.", Pending));
    }

    [Fact]
    public void Terms_revise_an_open_case_at_the_revision_the_requester_saw()
    {
        Assert.Equal(TermsVerdict.Revise, CaseLifecycle.ConfirmTerms("maya", Awaiting, 0, 7));
        Assert.Equal(TermsVerdict.Revise, CaseLifecycle.ConfirmTerms("maya", Pending, 2, 5));
        Assert.Equal(TermsVerdict.Unchanged, CaseLifecycle.ConfirmTerms("maya", Pending, 2, 3));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(8)]
    public void Terms_outside_the_catalogue_are_refused(int days)
    {
        Assert.Equal(TermsVerdict.OutsideCatalogue, CaseLifecycle.ConfirmTerms("maya", Pending, 2, days));
    }

    [Fact]
    public void Terms_are_hidden_from_anyone_but_the_requester_before_the_catalogue_is_checked()
    {
        Assert.Equal(TermsVerdict.Hidden, CaseLifecycle.ConfirmTerms("priya", Pending, 2, 99));
        Assert.Equal(TermsVerdict.Hidden, CaseLifecycle.ConfirmTerms("maya", null, 0, 3));
    }

    [Fact]
    public void Terms_are_stale_at_another_revision_or_after_the_review_closed()
    {
        Assert.Equal(TermsVerdict.Stale, CaseLifecycle.ConfirmTerms("maya", Pending, 1, 5));
        Assert.Equal(TermsVerdict.Stale, CaseLifecycle.ConfirmTerms("maya", Approved, 2, 5));
        Assert.Equal(TermsVerdict.Stale,
            CaseLifecycle.ConfirmTerms("maya", Pending with { State = CaseStates.Cancelled }, 2, 5));
    }

    [Fact]
    public void Cancellation_after_approval_is_allowed_and_keeps_the_approval_to_undo()
    {
        Assert.Equal(CancelVerdict.Cancel, CaseLifecycle.Cancel("maya", Approved, 2));
    }

    [Fact]
    public void Cancellation_is_repeatable_stale_or_hidden()
    {
        Assert.Equal(CancelVerdict.Cancel, CaseLifecycle.Cancel("maya", Awaiting, 0));
        Assert.Equal(CancelVerdict.AlreadyCancelled,
            CaseLifecycle.Cancel("maya", Approved with { State = CaseStates.Cancelled }, 2));
        Assert.Equal(CancelVerdict.Stale, CaseLifecycle.Cancel("maya", Approved, 1));
        Assert.Equal(CancelVerdict.Hidden, CaseLifecycle.Cancel("priya", Approved, 2));
    }
}
