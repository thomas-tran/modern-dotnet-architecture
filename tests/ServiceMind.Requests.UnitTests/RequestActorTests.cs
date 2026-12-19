using System.Security.Claims;
using ServiceMind.Requests.Api;
using Sinew;

namespace ServiceMind.Requests.UnitTests;

/// <summary>The lab host's X-Lab-Actor fixtures.</summary>
public sealed class RequestActorTests
{
    [Theory]
    [InlineData("maya", CallerKind.User, "inventory", "maya", null, null)]
    [InlineData("priya", CallerKind.User, "inventory", "priya", null, null)]
    [InlineData("other-reviewer", CallerKind.User, "other", "priya", null, null)]
    [InlineData("assistant", CallerKind.Agent, "inventory", null, "assistant", "maya")]
    public void Parse_maps_each_fixture_actor(string name, CallerKind kind, string tenant, string? userId,
        string? serviceId, string? actingFor)
    {
        var actor = LabActor.Parse(name);

        Assert.NotNull(actor);
        Assert.Equal((kind, tenant, userId, serviceId, actingFor),
            (actor.Kind, actor.Tenant, actor.UserId, actor.ServiceId, actor.ActingFor));
        Assert.Null(actor.Deadline);
    }

    [Theory]
    [InlineData("priya", true)]
    [InlineData("other-reviewer", true)]
    [InlineData("maya", false)]
    [InlineData("assistant", false)]
    public void Only_priyas_identity_carries_the_reviewer_role(string name, bool reviewer)
    {
        var roles = LabActor.Parse(name)!.Claims.Where(claim => claim.Type == ClaimTypes.Role).Select(claim => claim.Value);

        Assert.Equal(reviewer ? ["requests.reviewer"] : [], roles);
    }

    [Fact]
    public void The_fixture_grants_priya_review_of_inventory_only()
    {
        Assert.Equal([new RequestsReviewer("inventory", "priya")], LabActor.Reviewers);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("Maya")]
    [InlineData("PRIYA")]
    [InlineData(" maya")]
    [InlineData("priya ")]
    [InlineData("mallory")]
    [InlineData("other")]
    public void Parse_refuses_anything_but_an_exact_fixture_name(string name)
    {
        Assert.Null(LabActor.Parse(name));
    }
}
