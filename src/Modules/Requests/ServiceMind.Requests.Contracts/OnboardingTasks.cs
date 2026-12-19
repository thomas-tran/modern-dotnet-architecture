namespace ServiceMind.Requests.Contracts;

/// <summary>
/// The tasks an approved onboarding case requires. Requests declares them because it decides readiness: a case is ready
/// only when every required task has an accepted outcome. Fulfilment creates one task for each.
/// </summary>
public static class OnboardingTasks
{
    /// <summary>The required tasks, in catalogue order.</summary>
    public static IReadOnlyList<string> Required { get; } = ["repository", "database", "tools", "workspace", "training"];

    /// <summary>
    /// Whether <paramref name="kind"/> needs current training evidence, both before its provider call starts and before
    /// Requests accepts its result. Repository and workspace access always do; a contractor's database does too.
    /// </summary>
    public static bool NeedsTraining(string kind, bool contractor) =>
        kind is "repository" or "workspace" || (contractor && kind == "database");
}
