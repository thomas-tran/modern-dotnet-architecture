using System.Net;

namespace ServiceMind.Api.Tests;

/// <summary>The host refuses every caller that is not on a loopback address, whoever the actor is.</summary>
public sealed class LoopbackTests
{
    [Theory]
    [InlineData("192.0.2.10")]
    [InlineData("10.0.0.5")]
    [InlineData("2001:db8::1")]
    [InlineData("::ffff:192.0.2.10")]
    [InlineData(null)]
    public async Task Non_loopback_caller_is_refused_before_the_actor_is_read(string? address)
    {
        // null is what TestServer reports when no test filter sets an address.
        await using var remote = new RequestsApi(address is null ? null : IPAddress.Parse(address));

        using var response = await remote.SendAsync(HttpMethod.Get, "/requests/R42", "maya");

        await Reply.ProblemAsync(response, HttpStatusCode.Forbidden, "loopback-required");
    }

    [Fact]
    public async Task Non_loopback_caller_is_refused_before_its_body_is_read()
    {
        await using var remote = new RequestsApi(IPAddress.Parse("192.0.2.10"));

        using var response = await remote.SendJsonAsync(HttpMethod.Post, "/requests", null, "{not json");

        await Reply.ProblemAsync(response, HttpStatusCode.Forbidden, "loopback-required");
    }

    [Theory]
    [InlineData("127.0.0.1")]
    [InlineData("::1")]
    [InlineData("::ffff:127.0.0.1")]
    public async Task Loopback_caller_reaches_the_endpoints(string address)
    {
        await using var local = new RequestsApi(IPAddress.Parse(address));

        using var response = await local.SendAsync(HttpMethod.Get, "/requests/R42", "maya");

        await Reply.ProblemAsync(response, HttpStatusCode.NotFound, "request-not-found");
    }
}
