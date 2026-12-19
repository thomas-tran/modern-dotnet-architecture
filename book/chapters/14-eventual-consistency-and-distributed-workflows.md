# Chapter 14. Eventual consistency and distributed workflows

While Chapter 13 kept Timeline paused, every module did the work it had received, and the page could still show an incomplete history.

Return to that interval. Maya opens the case and sees **Awaiting fulfilment**. The activity panel ends with her edit. She asks whether Priya actually approved. Adding more duplicate protection cannot answer that question. The interface needs to distinguish an authoritative fact from a useful copy that has fallen behind.

A **projection** is a view derived from information owned elsewhere and built for a particular read, such as an activity list. **Eventual consistency** allows related views to reflect a change at different times under a defined recovery model. It does not promise a particular delay or make every disagreement harmless. We need to identify which view may lag, how it catches up and which actions must consult the owner.

## Separate the answer from its history

Requests records Priya’s approval (D4) and the current state of Maya’s case. Fulfilment tracks the allocation (O7) and what the provider reports. Timeline builds the activity history from the messages it has received. The case page can display all three. Show which part describes current status and which part may still be catching up. Figure 14.1 shows where each part comes from.

```mermaid
flowchart TB
    accTitle: Figure 14.1
    accDescr: Requests receives provider outcomes from Fulfilment and writes authoritative case status. It publishes committed approval and status facts to Timeline. The page reads current status from Requests and the history processed to date from Timeline.
    subgraph Owners[Records written by their responsible modules]
        R[Requests · D4 and current case]
        F[Fulfilment · O7 and provider result]
    end
    R -->|Approval fact| T[Timeline · derived activities]
    F -->|Outcome for O7| R
    R -->|Accepted state facts| T
    R -->|Current permitted status| Page[Case page]
    T -->|Activities through recorded progress| Page
```

*Figure 14.1. The page combines records with different freshness and authority. Timeline may explain the history, while Requests decides the current case status.*

A green activity panel cannot establish that the provider result was accepted. An empty panel cannot erase D4. The page should show the current authoritative status and make delayed activity explicit. A useful message is “Approval recorded. Activity updates are delayed.” It tells Maya which part of the screen is incomplete.

**Read-your-writes** consistency means a caller's subsequent read reflects their own successful change within the promised scope. Priya's confirmation can display D4 directly from the committed response in Chapter 11, or read it from Requests. Immediately replacing that confirmation with a lagging projection would break the user's expectation even though no decision was lost.

This does not require every report to read the owning tables on every refresh. State which information may lag. Have Requests check the current case state and the caller’s permission whenever it receives a command to change the case.

## Make arrival order part of the contract

A **distributed workflow** crosses independent execution and failure boundaries. It can have those boundaries even when several participants share a host. A message can wait, repeat or overtake another message on a different delivery path.

Suppose Requests publishes selected status snapshots carrying the case-state version from Chapter 9, which increases with every accepted change. A status snapshot is a complete statement of the selected state at that version. The case-state version differs from the review revision. Maya can cancel the request without changing the three-day terms of revision 2 that Priya reviewed.

Use this worked history. It runs past Ready: after Requests accepts the provider's reference for the new database, Ref7, Maya withdraws the request.

| Requests case-state version | Established state | Meaning for the current-status projection |
| --- | --- | --- |
| 4 | Awaiting fulfilment | D4 exists and allocation is owed. |
| 5 | Ready | Requests accepted the result of O7. |
| 6 | Cancelled, cleanup pending | Maya withdrew the request and the owner recorded cleanup work. |

These version numbers are illustrative source positions, not additional identifiers from the SQLite lesson. The status contract must actually carry the agreed version before a consumer can enforce ordering.

Deliver version 6 first, then version 5. A handler that overwrites state on every arrival will show Ready after cancellation. Inbox protection does not help because the two messages have different identities and both are genuine.

For a self-contained status snapshot, store the source version with the projection and update only when the incoming version is greater. Keep the projection change and its handling evidence in the same consumer transaction. Timeline keeps its own copy of the latest status so its activity panel can label where the history stands. The page still takes the authoritative status from Requests.

```sql
UPDATE timeline.case_status
SET state = @incoming_state,
    source_version = @incoming_version
WHERE tenant_id = @tenant
  AND request_id = @request
  AND source_version < @incoming_version;
```

This is the update for an existing projection row in a PostgreSQL Timeline adapter. The companion does not implement this current-status projection, so treat the SQL as a design walkthrough. The insert path needs a unique tenant/case key and a concurrency-safe insert-or-update protocol. The SQL does not implement that first-row path by itself. Exercise both paths under competing deliveries.

A zero-row update can mean the projection is already current or the row is absent. The handler must distinguish those conditions instead of silently skipping a first update. A repeated source version with different state is a contract conflict worth investigating.

### Decide whether a gap can be skipped

A **change message** describes a transition rather than a complete selected state. “Move to the next state” needs the correct prior state. A full status snapshot saying “Cancelled, cleanup pending at version 6” does not need versions 4 and 5 to describe version 6.

If a consumer receives version 6 while holding 4, choose recovery according to that payload contract. A self-contained status snapshot may advance directly. A required change sequence may need buffering or a fresh authorised status snapshot. Do not wait for every source version if some versions represent internal facts outside this subscriber's contract.

An activity history has another requirement. A latest status snapshot can repair the current status without recreating a missing approval entry. Preserve immutable source identities for activities and define an authorised history export or backfill when a complete history is required.

## Investigate the missing activity

Read Figure 14.2 from Maya’s chair. Stop just before Timeline resumes. Could she truthfully see a newer case status beside an activity list whose last entry is still her edit? Identify the record that supplies each panel. Then follow E9 to the paused subscriber and decide whether replaying the allocation command would repair the display. The saved SQLite lesson provides D4 and the receiving job O7. In the companion, Fulfilment reports O7’s result as `ResourceProvisionedV1` and Requests decides readiness, as the figure shows. Its Timeline records only the approval fact, so the accepted-state fact sent to Timeline is part of the design rather than the code.

```mermaid
sequenceDiagram
    accTitle: Figure 14.2
    accDescr: While the Timeline subscriber is paused, its subscription retains E9 for D4. Fulfilment reports Ref7 for O7. Requests accepts readiness and the subscription retains that fact too. Maya can see Ready with incomplete activity. After delivery resumes, Timeline applies the facts and checks their versions.
    participant M as Maya
    participant R as Requests
    participant F as Fulfilment
    participant Q as Timeline subscription
    participant T as Timeline
    Note over Q,T: Consumer paused, subscription already exists
    R-->>Q: Retain E9 for D4
    F-->>R: Outcome for O7 with Ref7
    R->>R: Check current case and accept readiness
    R-->>Q: Retain accepted-state fact
    M->>R: Read permitted current case
    R-->>M: Ready
    M->>T: Read activity
    T-->>M: History still incomplete
    Q-->>T: Resume retained deliveries
    T->>T: Commit activities and current-version guard
```

*Figure 14.2. Paused consumption delays the activity view while the case owner can progress. Retained delivery provides a catch-up path when the subscriber resumes.*

Build the diagnostic walkthrough in this order.

1. **Confirm D4 with Requests.** A missing activity is insufficient evidence of a missing decision.
2. **Locate the outgoing E9.** If it is still pending, investigate the relay before the activity consumer.
3. **Inspect the intended destination.** Determine whether the queue or subscription existed when publication occurred and whether it retains the delivery.
4. **Read Timeline's failure classification.** A stopped worker, an unsupported contract and a database error need different repairs.
5. **Resume a recoverable delivery.** Check its effect and source identity, then compare the activity with D4.
6. **Deliver the older status after a newer one.** Verify that history remains truthful and the current-status projection does not regress.

If the queue existed and retained E9, restoring the consumer can be sufficient. If no subscription existed when E9 was published, starting one later does not manufacture the missing event. That second case requires a history source or backfill.

## Rebuild without losing concurrent changes

**Backfill** supplies data from before the current processing path. For Timeline, an authorised export of decisions can establish old activities. Its switch to live updates must account for decisions committed while the export runs.

If the source supports a consistent historical export and retained later changes, stable identities let the consumer handle overlap. Without that source capability, choose a controlled pause or another explicit reconstruction method. A plausible-looking view is insufficient evidence of complete history.

Chapter 35 owns the full projection migration: source positions, backfill, live catch-up, reconciliation and read cutover. Here the diagnostic decision is whether ordinary retained delivery can recover the missing activity or whether historical reconstruction is required.

A **checkpoint** records progress through a source that provides such a position. Advance it in the same local transaction as the projection effect. Saving the checkpoint first can skip the effect after a crash.

As Chapter 12 noted, the outbox holds outgoing obligations, not an authoritative history. Nor is it automatically a permanent archive for future subscribers. Set retention and export responsibility according to the history the application promises.

## Keep delayed displays from authorising current actions

Return to version 6 cancellation. Timeline may still show Ready. Maya might click an old resource link or an operator might see a retry button from an earlier projection.

Every state-changing operation rechecks current case state and caller authority. A stale interface can receive a safe conflict and a refreshed explanation. It must not directly set the owner's status or provision another resource.

Compare three observations.

| Observation | Legitimate inference | Unsafe inference |
| --- | --- | --- |
| D4 exists | Priya accepted revision 2 at the recorded time. | The request is still active now. |
| Ref7 is reported for O7 | The provider created an identifiable resource. | Maya may use it after cancellation. |
| Timeline lacks D4 | The activity history may be behind or incomplete. | Priya must approve again. |

A message can include more facts to avoid a lookup, but copied facts have a time and purpose. Current execution authority may still require the owner. If that owner is unavailable, the consumer waits or follows the explicitly chosen freshness policy. It cannot infer permission from historical approval.

### Exercise the two empty screens

Imagine two identical empty activity panels. In one environment the consumer was paused with a durable queue already bound. In the other, the queue was created after approval. Write the evidence that distinguishes them and choose a recovery.

The first can consume retained deliveries. The second needs an authorised source of prior history. Retrying the same worker does not close the second gap. Next deliver a version 5 Ready status snapshot after version 6 cancellation. The history may retain both facts, while current status remains cancelled.

## Run, expect, break

**Run.** From the repository root, build the onboarding demo in Release and run its acceptance script. Give the script a data directory that does not exist yet.

```powershell
dotnet build -c Release src/ServiceMind.Demo
./scripts/Test-ServiceMindDemo.ps1 -Binary src/ServiceMind.Demo/bin/Release/net10.0/ServiceMind.Demo.exe -DataPath artifacts/demo-chapter14
```

On Linux or macOS, drop the `.exe` extension.

The script drives the companion's whole onboarding demo, so it relies on records that later chapters develop. Its case is Maya's onboarding plan, P12, the demo's record of her whole onboarding request, which Chapter 20 develops. The assistant's revoked access belongs to Chapter 22, and the cancellation that keeps Maya's earlier repository access belongs to Chapter 20. In this chapter, focus on what the run shows about Timeline.

**Expect.** The first stage applies the approval checks of Chapters 9 and 11 to P12 and prints the first line. The second stage resumes the relay but keeps Timeline paused, and it arranges for the provider's next reply to be lost. P12 must show three ready tasks and one notification with no timeline entries, and Fulfilment must recover the lost reply as one database. The script then resumes Timeline and waits until the plan is complete and has its history. The second line printed is:

```text
Maya: lost provider reply recovered one resource. Timeline caught up, assistant revocation held, and cancellation preserved existing access.
```

For this chapter, the clause that matters is `Timeline caught up`. The owners' work progressed while the activity list stayed empty, and the history appeared once Timeline resumed. The lost reply is interruption B from Chapter 11, resolved without a second database.

**Break.** In the script, find the first `Set-Controls $false $false $false $false` line, which resumes Timeline after the second stage. Change it to `Set-Controls $false $true $false $false` so Timeline stays paused. The script then stops after about 15 seconds with `Timed out waiting for P12. Last observation was` followed by the plan as Maya reads it. In that observation the `timeline` list is still empty. The owners have done their work, and only a resumed Timeline consumer can supply its history. Restore the line afterwards.

Now change the question. The current case is correctly cancelled, but Ref7 still exists at the provider. Every view can converge and the team can still owe cleanup. Chapter 15, *Sagas, compensation and long-running processes*, models that obligation so it survives another restart.

[Book contents](../CONTENTS.md) · [Previous chapter](13-idempotency-inboxes-and-duplicate-delivery.md) · [Next chapter](15-sagas-compensation-and-long-running-processes.md)
