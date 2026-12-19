# Coordinate a major incident and verify automated recovery

Run the [React workspace](07-workspace.md). This lab uses the same .NET 10 host, Sinew 1.0.0 dispatch, signed caller boundary and SQLite or PostgreSQL transactions as the other ServiceMind workflows.

## Declare and communicate

1. Report a VPN issue as Maya with organisation-wide impact, and a related VPN issue as Daniel. As Service Desk analyst, hand off both incidents to Network Support. The first has critical priority.
2. Sign in as Network incident commander, open **Major incidents**, and declare a major incident from both current incident revisions. Each linked case belongs to the same specialist service. A single open P1 incident is sufficient to declare a major incident. Up to twenty incidents can be linked.
3. Record a private coordination note and publish a separate requester-visible investigating update. As Maya, open **Service updates**. She sees the published communication and service, while the private notes, linked incident details and commander remain restricted.
4. Ask the Network on-call responder to acknowledge the critical alert. The incident revision changes. Refresh the major incident so that any subsequent recovery request captures the current revision. Use Payroll Support and its corresponding commander, reviewer and on-call roles to repeat the exercise for payroll.

## Diagnose and request a review

1. As Oliver, publish a knowledge article for the specialist service that matches the symptoms. Return to the commander's workspace and choose **Find diagnostic evidence**. The evidence assistant reports the linked incident states, acknowledgements and requester confirmations. It retrieves a permitted active knowledge revision and can use the optional local reranking adapter to select a source. Its output requires human investigation.
2. Inspect the citation. Record the verified diagnosis and the exact requester-facing recovery guidance. Optionally include the reviewed article revision. Choose **Request recovery approval**. The saved plan captures the major incident revision and each target's current revision and initial state. Unacknowledged P1 alerts block the request.
3. As Network recovery reviewer, open **Recovery workflows**. Review the exact scope, diagnosis and proposed requester guidance. The reviewer needs `ServiceMind.RecoveryReviewer` and the matching specialist queue role. The commander who requested the workflow cannot approve it, even with both roles.
4. Withdraw a cited article or update a target incident before approval and retry. The API returns HTTP 409. Decline or cancel the stale workflow and submit a fresh one. A commander may take over a major incident within the matching queue. That action changes the major incident revision and supersedes any unexecuted assessment tied to the prior commander.

## Observe the recovery run

Approve an eligible request. An independent reviewer gives the persisted recovery grant a ten-minute execution window. The worker checks the stored scope and active citation immediately before applying the fixed recovery recipe.

```mermaid
stateDiagram-v2
    [*] --> PendingReview
    PendingReview --> Approved: Independent approval
    PendingReview --> Declined: Reviewer declines
    PendingReview --> Cancelled: Cancel
    Approved --> Cancelled: Cancel before execution
    Approved --> Blocked: Expiry or changed evidence
    Approved --> AwaitingConfirmation: Commit approved guidance
    AwaitingConfirmation --> Completed: All requesters confirm
    AwaitingConfirmation --> Blocked: Scope or recovery state changed
```

1. Observe the workflow progress. In one serializable SQL transaction the worker records the approved guidance on the linked open incident records, preserves their original response deadlines, attributes activity to the workflow ID, and moves the major incident to monitoring. If any target revision or authorized scope changes before execution, the entire operation is blocked.
2. As commander, publish an appropriate monitoring update. Switch to Maya and Daniel, and confirm each individual recovery in **My incidents**. The workflow remains in confirmation state until both requesters have verified recovery.
3. Observe the workflow complete and the major incident move to recovered. The worker records these state transitions and history atomically. It uses the actual incident verification timestamps as evidence.
4. Publish a resolved service update as commander. Record the post-incident review with verified cause, timeline, outcomes and preventive work. Close the major incident.

## Inspect reliability and boundaries

| Responsibility | Implementation |
| --- | --- |
| Incident command | `major_incidents` and `major_incident_links` own the service, commander, revisions, state and linked cases. |
| Communications | `major_communications` stores explicit public messages separately from private activity. |
| Recovery plan | `recovery_runs` and `recovery_targets` retain the immutable diagnosis, requester guidance, optional citation, exact target revisions, independent decision and execution expiry. |
| Execution | The recovery worker uses due work indexed by state and time. PostgreSQL uses serializable transactions and row locks with `SKIP LOCKED`, allowing competing web replicas to process due runs without applying a run twice. SQLite serializes local writes. |
| Recovery observation | The worker checks all linked requester verification records, and the same transaction commits completion and the major incident recovered state. |
| Diagnosis | The assistant uses saved queue-scoped symptoms and active knowledge. It rechecks the major and incident evidence after optional local model reranking. It cannot approve a workflow or produce a provider operation. |
| Audit | Accepted transitions and their actor, action, evidence and revision are recorded in `ops_activity`. The existing incident timeline records the workflow action with its stable workflow ID. |

The recovery worker runs in web replicas by default. An operator can set `Recovery:WorkerEnabled=false` to pause that replica's execution while retaining approvals and plans. Another enabled replica can continue work. The approval is a short-lived recorded business grant under the authenticated reviewer's role at decision time. Application cancellation, a changed command assignment, revised targets, withdrawn citations and expiry are checked before execution. Live Entra membership revocation follows the configured identity-session freshness policy.

This recipe automates the bounded incident records and observes recovery. The actual service restoration is independently performed and verified by the human response team. Future external execution recipes need provider-level idempotency, current capability checks and reconciliation of ambiguous outcomes. The present service boundary covers VPN and payroll, with public communications inside ServiceMind and the existing local on-call inbox.

## Verify the workflow and recovery

Run the [workspace browser suite](07-workspace.md#verify-the-react-workflow). The major incident scenario publishes a service update, withdraws a cited diagnosis source, checks reviewer permissions, approves revised guidance and waits for each requester. The payroll scenario rejects stale target revisions, duplicate active runs and unapproved or cancelled work. The mobile scenario checks major incident, recovery and public communications navigation.

Run the [signed PostgreSQL integration suite](../../../docs/servicemind/LOCAL-PRODUCTION-VERIFICATION.md) with `-VerifyLocalRecovery`. It starts the web host with recovery execution paused, stores an independently approved run and verifies that no target was changed, then restarts with two enabled web executors. It checks the retained approval, blocks a changed queue, withdrawn source, expired grant and cancelled grant before mutation, verifies that guidance is recorded once and restores the completed and blocked run histories in a separate database.

On 17 December 2026 all twelve workspace scenarios passed on the native Windows host and the packaged Linux container. The expanded signed integration suite passed. The local mixed service desk workload completed all 225 requests at 17 ms p95. PostgreSQL restart readiness took 4.98 seconds, and logical backup, restore and application-level verification took 2.89 seconds. These observations use signed synthetic callers and a small local dataset. [Raw observations and recovery timings](../benchmarks/pilot-local/README.md)

The local ranker fixture also passed valid bounded citation selection for VPN, deterministic fallback when the fixture returned an out-of-range payroll choice, and abstention after knowledge withdrawal. Live model quality, Entra browser sign-in, cloud failover and production paging remain qualification gates.
