namespace ServiceMind.Onboarding.ParityTests;

/// <summary>
/// Every observation in which the composed modules may differ from the baseline recorded against the original demo,
/// with the reason. A difference not listed here fails the parity test, and so does a listed one whose observation is
/// none of the accepted values.
/// </summary>
internal static class AcceptedDifferences
{
    /// <summary>An accepted change to one baseline line, matched by its key, with every observation it may show.</summary>
    internal sealed record Difference(string Key, string[] Accepted, string Reason);

    internal static readonly Difference[] All =
    [
        new("approval.read", ["200 state=approved revision=1 days=3 reuse=false decision=D1 contractor=false training=false grant=false candidate=null/rules fallback progress=awaiting-fulfilment tasks=[]"],
            "Tasks appear once Fulfilment accepts FulfilRequestV1. The relay is paused here, so the approved case has no tasks yet; the demo used to insert retained task rows with the decision."),
        new("approval.read-again", ["200 state=approved revision=1 days=3 reuse=false decision=D1 contractor=false training=false grant=false candidate=null/rules fallback progress=awaiting-fulfilment tasks=[]"],
            "Tasks appear once Fulfilment accepts FulfilRequestV1. The relay is paused here, so the approved case has no tasks yet; the demo used to insert retained task rows with the decision."),
        new("approval.ledger", ["200 staged=[FulfilRequestx1,PlanApprovedx1]"],
            "The ledger lists the module messages: Requests stages FulfilRequestV1 and RequestApprovedV1 (shown as PlanApproved) and CancelOperationV1. Submission, terms and evidence are recorded by Requests and need no message, and LaunchPlan is replaced by FulfilRequest."),
        new("cancel-before.ledger", ["200 staged=[]"],
            "The ledger lists the module messages: Requests stages FulfilRequestV1 and RequestApprovedV1 (shown as PlanApproved) and CancelOperationV1. Submission, terms and evidence are recorded by Requests and need no message, and LaunchPlan is replaced by FulfilRequest."),
        new("cancel-after.ledger", ["200 staged=[CancelOperationx1,FulfilRequestx1,PlanApprovedx1]"],
            "The ledger lists the module messages: Requests stages FulfilRequestV1 and RequestApprovedV1 (shown as PlanApproved) and CancelOperationV1. Submission, terms and evidence are recorded by Requests and need no message, and LaunchPlan is replaced by FulfilRequest."),
        new("evidence.ledger", ["200 staged=[]"],
            "The ledger lists the module messages: Requests stages FulfilRequestV1 and RequestApprovedV1 (shown as PlanApproved) and CancelOperationV1. Submission, terms and evidence are recorded by Requests and need no message, and LaunchPlan is replaced by FulfilRequest."),
        new("fulfilment.ledger", ["200 staged=[CancelOperationx1,FulfilRequestx1,PlanApprovedx1,ReleaseResourcex3,ResourceProvisionedx5,ResourceReleasedx3]"],
            "The ledger lists the module messages of the book's topology. Requests stages FulfilRequestV1, RequestApprovedV1 (shown as PlanApproved), CancelOperationV1 and one ReleaseResourceV1 for each created resource it knew when the case was cancelled. Fulfilment publishes one ResourceProvisionedV1 for each task and one ResourceReleasedV1 for each confirmed release. Task outcomes are activity read from Fulfilment, not messages, and submission, terms and evidence need no message."),
        new("fulfilment.ledger-cancelled-after-approval", ["200 staged=[CancelOperationx1,FulfilRequestx1,PlanApprovedx1]"],
            "The ledger lists the module messages: Requests stages FulfilRequestV1 and RequestApprovedV1 (shown as PlanApproved) and CancelOperationV1. Submission, terms and evidence are recorded by Requests and need no message, and LaunchPlan is replaced by FulfilRequest."),
        new("fulfilment.complete", ["200 state=ready revision=1 days=3 reuse=false decision=D1 contractor=false training=true grant=false candidate=null/rules fallback progress=complete tasks=[database:ready:O1:ref=database-<id>:owned=true,repository:ready:O2:ref=inventory-contributor-maya:owned=false,tools:ready:O3:ref=tools-<id>:owned=true,training:ready:O4:ref=training-<id>:owned=false,workspace:ready:O5:ref=workspace-<id>:owned=true]"],
            "Requests accepts readiness from Fulfilment's ResourceProvisionedV1 outcomes and moves the case from approved to ready once every required task has an accepted outcome (Figure R.3). The demo kept the case approved and derived completion from the tasks alone."),
        new("approval.key-97-characters", ["200 revision=1 decision=D2"],
            "Requests accepts an Idempotency-Key of 1 to 128 characters (the ROADMAP's accepted difference); the demo allowed 96. The extra decision renumbers the later decision aliases from D2 to D3."),
        new("cancel-after.approve", ["200 revision=1 decision=D3"],
            "Requests accepts an Idempotency-Key of 1 to 128 characters (the ROADMAP's accepted difference); the demo allowed 96. The extra decision renumbers the later decision aliases from D2 to D3."),
        new("cancel-after.replay-approval", ["200 revision=1 decision=D3"],
            "Requests accepts an Idempotency-Key of 1 to 128 characters (the ROADMAP's accepted difference); the demo allowed 96. The extra decision renumbers the later decision aliases from D2 to D3."),
        new("fulfilment.cancelled-after-approval", ["200 state=cancelled revision=1 days=3 reuse=false decision=D3 contractor=false training=false grant=false candidate=null/rules fallback progress=cancelled-settled tasks=[database:cancelled:O6:owned=false,repository:cancelled:O7:owned=false,tools:cancelled:O8:owned=false,training:cancelled:O9:owned=false,workspace:cancelled:O10:owned=false]"],
            "Requests accepts an Idempotency-Key of 1 to 128 characters (the ROADMAP's accepted difference); the demo allowed 96. The extra decision renumbers the later decision aliases from D2 to D3."),
        new("cancel-after.cancel", ["200 state=cancelled revision=1 days=3 reuse=false decision=D3 contractor=false training=false grant=false candidate=null/rules fallback progress=cancelled-cleanup-pending tasks=[]"],
            "Fulfilment applies the cancellation when CancelOperationV1 arrives, not in the Requests transaction. With the relay paused the plan reports cleanup pending and has no tasks yet; the settled outcome is unchanged (fulfilment.cancelled-after-approval)."),
        new("grant.daniel-own-plan", ["200 durationMinutes=10 enabled=true"],
            "Delegation is a requester's right in Requests (Chapter 22), so Daniel may grant the assistant read access to his own plan; the fixture used to allow Maya only."),
        new("fulfilment.cancel", ["200 state=cancelled revision=1 days=3 reuse=false decision=D1 contractor=false training=true grant=false candidate=null/rules fallback progress=cancelled-cleanup-pending tasks=[database:ready:O1:ref=database-<id>:owned=true,repository:ready:O2:ref=inventory-contributor-maya:owned=false,tools:ready:O3:ref=tools-<id>:owned=true,training:ready:O4:ref=training-<id>:owned=false,workspace:ready:O5:ref=workspace-<id>:owned=true]", "200 state=cancelled revision=1 days=3 reuse=false decision=D1 contractor=false training=true grant=false candidate=null/rules fallback progress=cancelled-cleanup-pending tasks=[database:ready:O1:ref=database-<id>:owned=true,repository:preserved:O2:ref=inventory-contributor-maya:owned=false,tools:ready:O3:ref=tools-<id>:owned=true,training:preserved:O4:ref=training-<id>:owned=false,workspace:ready:O5:ref=workspace-<id>:owned=true]", "200 state=cancelled revision=1 days=3 reuse=false decision=D1 contractor=false training=true grant=false candidate=null/rules fallback progress=cancelled-cleanup-pending tasks=[database:release-pending:O1:ref=database-<id>:owned=true,repository:preserved:O2:ref=inventory-contributor-maya:owned=false,tools:release-pending:O3:ref=tools-<id>:owned=true,training:preserved:O4:ref=training-<id>:owned=false,workspace:release-pending:O5:ref=workspace-<id>:owned=true]"],
            "Fulfilment applies the cancellation when CancelOperationV1 arrives and releases each created resource when the ReleaseResourceV1 that Requests staged with the cancellation arrives, both a moment after the reply. The reply shows the tasks before (usually) either delivery, after the cancellation only (shared access preserved, created resources still ready) or after both; fulfilment.cancelled shows the same settled outcome as before."),
    ];

    /// <summary>Pairs each baseline line with the observation at the same position and returns every mismatch.</summary>
    internal static IReadOnlyList<string> Mismatches(IReadOnlyList<string> baseline, IReadOnlyList<string> observed)
    {
        var accepted = All.ToDictionary(item => item.Key, item => item.Accepted, StringComparer.Ordinal);
        var mismatches = new List<string>();
        foreach (var (expected, actual) in baseline.Zip(observed))
        {
            var key = expected[..expected.IndexOf(": ", StringComparison.Ordinal)];
            var ok = accepted.TryGetValue(key, out var values)
                ? values.Any(value => actual == $"{key}: {value}")
                : actual == expected;
            if (!ok) mismatches.Add($"expected {expected}\n  actual {actual}");
        }
        if (baseline.Count != observed.Count)
            mismatches.Add($"{baseline.Count} baseline lines, {observed.Count} observed");
        return mismatches;
    }
}
