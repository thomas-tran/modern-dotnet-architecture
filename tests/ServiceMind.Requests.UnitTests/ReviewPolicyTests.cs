using ServiceMind.Requests.Api;
using Sinew;

namespace ServiceMind.Requests.UnitTests;

/// <summary>
/// The lab host's access policy admits the reviewer role. It ignores the tenant: other-reviewer passes it, and the
/// module's grant check is what keeps that identity away from Inventory cases.
/// </summary>
public sealed class ReviewPolicyTests
{
    private const string Review = "Requests.Review";

    [Theory]
    [InlineData("priya")]
    [InlineData("other-reviewer")]
    public async Task Review_policy_allows_a_caller_with_the_reviewer_role(string actor)
    {
        var decision = await EvaluateAsync(Review, LabActor.Parse(actor)!);

        Assert.True(decision.Allowed);
        Assert.Null(decision.Reason);
    }

    [Theory]
    [InlineData("maya")]
    [InlineData("assistant")]
    public async Task Review_policy_denies_fixture_actors_without_the_role(string actor)
    {
        AssertDenied(await EvaluateAsync(Review, LabActor.Parse(actor)!));
    }

    [Fact]
    public async Task Review_policy_denies_another_user_of_the_reviewer_tenant()
    {
        AssertDenied(await EvaluateAsync(Review, Actors.Sam));
    }

    [Theory]
    [InlineData("requests.review")]
    [InlineData("Requests.Approve")]
    [InlineData("")]
    public async Task Review_policy_denies_priya_any_other_policy(string policy)
    {
        AssertDenied(await EvaluateAsync(policy, LabActor.Parse("priya")!));
    }

    private static ValueTask<AccessDecision> EvaluateAsync(string policy, ICallerContext caller) =>
        new LabAccessPolicy().EvaluateAsync(policy, caller, TestContext.Current.CancellationToken);

    private static void AssertDenied(AccessDecision decision)
    {
        Assert.False(decision.Allowed);
        Assert.Equal("reviewer-required", decision.Reason);
    }
}
