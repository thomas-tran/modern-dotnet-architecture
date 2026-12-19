namespace ServiceMind.Onboarding.ParityTests;

/// <summary>
/// Runs the parity scenarios against the built demo host and compares the observations with the baseline recorded
/// before the port, after applying the accepted differences. Set SERVICEMIND_UPDATE_PARITY=1 to rewrite the
/// observed file next to the baseline for review; the baseline itself is only ever replaced by hand.
/// </summary>
public sealed class ParityTests
{
    [Fact]
    public async Task The_onboarding_scenarios_match_the_recorded_baseline()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var host = await DemoHost.StartAsync(ct);
        var observed = await new ParityScenarios(host, ct).RunAsync();

        var folder = Path.Combine(DemoHost.Metadata("RepositoryRoot"), "tests", "ServiceMind.Onboarding.ParityTests");
        if (Environment.GetEnvironmentVariable("SERVICEMIND_UPDATE_PARITY") == "1")
            await File.WriteAllLinesAsync(Path.Combine(folder, "parity-observed.txt"), observed, ct);

        var baseline = await File.ReadAllLinesAsync(Path.Combine(folder, "parity-baseline.txt"), ct);
        var mismatches = AcceptedDifferences.Mismatches(baseline, observed);
        Assert.True(mismatches.Count == 0, $"{mismatches.Count} parity differences:\n" + string.Join("\n", mismatches));
    }
}
