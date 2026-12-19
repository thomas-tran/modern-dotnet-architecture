using ServiceMind.Requests.Domain;

namespace ServiceMind.Requests.UnitTests.Domain;

/// <summary>The Chapter 6 approval rules, with no storage: each verdict from plain facts.</summary>
public sealed class ApprovalPolicyTests
{
    private static readonly Review PendingR42 = new("inventory", "maya", Revision: 2, Pending: true);
    private static readonly Reviewer Priya = new("inventory", "priya", Human: true, Assigned: true);

    [Fact]
    public void An_assigned_human_reviewer_may_approve_the_revision_they_saw()
    {
        Assert.Equal(Verdict.Allow, ApprovalPolicy.Decide(Priya, PendingR42, seen: 2));
    }

    [Fact]
    public void A_stale_revision_must_be_refreshed()
    {
        Assert.Equal(Verdict.Refresh, ApprovalPolicy.Decide(Priya, PendingR42, seen: 1));
    }

    [Fact]
    public void A_case_that_is_not_pending_must_be_refreshed()
    {
        Assert.Equal(Verdict.Refresh, ApprovalPolicy.Decide(Priya, PendingR42 with { Pending = false }, seen: 2));
    }

    [Fact]
    public void The_requester_may_not_approve_their_own_case_even_as_an_assigned_reviewer()
    {
        var own = PendingR42 with { Owner = "priya" };

        Assert.Equal(Verdict.Forbidden, ApprovalPolicy.Decide(Priya, own, seen: 2));
        Assert.Equal(Verdict.Forbidden, ApprovalPolicy.Decide(Priya, own, seen: 1));
    }

    [Fact]
    public void An_agent_may_not_approve_even_with_a_grant()
    {
        Assert.Equal(Verdict.Forbidden, ApprovalPolicy.Decide(Priya with { Human = false }, PendingR42, seen: 2));
    }

    [Fact]
    public void A_missing_case_is_hidden()
    {
        Assert.Equal(Verdict.Hidden, ApprovalPolicy.Decide(Priya, null, seen: 2));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void A_reviewer_in_another_tenant_sees_nothing_whatever_revision_they_name(int seen)
    {
        Assert.Equal(Verdict.Hidden, ApprovalPolicy.Decide(Priya with { Tenant = "other" }, PendingR42, seen));
    }

    [Fact]
    public void A_colleague_without_a_grant_sees_nothing()
    {
        var sam = new Reviewer("inventory", "sam", Human: true, Assigned: false);

        Assert.Equal(Verdict.Hidden, ApprovalPolicy.Decide(sam, PendingR42, seen: 2));
        Assert.False(ApprovalPolicy.CanSee(sam, PendingR42));
    }

    [Fact]
    public void The_requester_can_see_their_own_case_without_a_grant()
    {
        Assert.True(ApprovalPolicy.CanSee(new Reviewer("inventory", "maya", Human: true, Assigned: false), PendingR42));
    }
}
