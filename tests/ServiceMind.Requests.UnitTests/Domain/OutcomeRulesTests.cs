using ServiceMind.Requests.Domain;

namespace ServiceMind.Requests.UnitTests.Domain;

/// <summary>The guarded acceptance of a provider outcome, with no storage.</summary>
public sealed class OutcomeRulesTests
{
    private static readonly RequestCase Approved = new("inventory", "R42", "maya", "Database.", CaseStates.Approved, 2,
        3, "d4", "o7");

    [Theory]
    [InlineData(CaseStates.Approved, 2, "tools", false, nameof(OutcomeVerdict.Accept))]
    [InlineData(CaseStates.Approved, 2, "repository", true, nameof(OutcomeVerdict.Accept))]
    [InlineData(CaseStates.Ready, 2, "tools", false, nameof(OutcomeVerdict.Accept))]
    [InlineData(CaseStates.Approved, 2, "repository", false, nameof(OutcomeVerdict.EvidenceExpired))]
    [InlineData(CaseStates.Approved, 2, "workspace", false, nameof(OutcomeVerdict.EvidenceExpired))]
    [InlineData(CaseStates.Blocked, 2, "tools", true, nameof(OutcomeVerdict.EvidenceExpired))]
    [InlineData(CaseStates.Cancelled, 2, "tools", true, nameof(OutcomeVerdict.Cancelled))]
    [InlineData(CaseStates.Cancelled, 1, "tools", true, nameof(OutcomeVerdict.Cancelled))]
    [InlineData(CaseStates.Approved, 1, "tools", true, nameof(OutcomeVerdict.Superseded))]
    [InlineData(CaseStates.PendingReview, 2, "tools", true, nameof(OutcomeVerdict.Superseded))]
    public void An_outcome_is_accepted_only_for_the_approved_revision_with_current_evidence(string state, int revision,
        string task, bool trainingCurrent, string expected) =>
        Assert.Equal(expected,
            OutcomeRules.Classify(Approved with { State = state }, revision, task, trainingCurrent).ToString());

    [Fact]
    public void A_contractor_database_needs_evidence_and_a_staff_database_does_not()
    {
        Assert.Equal(OutcomeVerdict.Accept, OutcomeRules.Classify(Approved, 2, "database", false));
        Assert.Equal(OutcomeVerdict.EvidenceExpired,
            OutcomeRules.Classify(Approved with { Contractor = true }, 2, "database", false));
    }

    [Fact]
    public void A_case_without_a_decision_accepts_nothing() =>
        Assert.Equal(OutcomeVerdict.Superseded,
            OutcomeRules.Classify(Approved with { DecisionId = null }, 2, "tools", true));

    [Fact]
    public void Readiness_needs_every_required_task()
    {
        Assert.False(OutcomeRules.IsReady(["repository", "database", "tools", "workspace"]));
        Assert.False(OutcomeRules.IsReady(["repository", "repository", "database", "tools", "workspace"]));
        Assert.True(OutcomeRules.IsReady(["training", "workspace", "tools", "database", "repository"]));
    }

    [Fact]
    public void Each_refusal_has_a_stable_reason()
    {
        Assert.Null(OutcomeRules.Reason(OutcomeVerdict.Accept));
        Assert.Equal(["cancelled", "superseded", "evidence-expired"],
            new[] { OutcomeVerdict.Cancelled, OutcomeVerdict.Superseded, OutcomeVerdict.EvidenceExpired }
                .Select(OutcomeRules.Reason));
    }
}
