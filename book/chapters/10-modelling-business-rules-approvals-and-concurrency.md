# Chapter 10. Modelling business rules, approvals and concurrency

**Draft · Proposed design and acceptance criteria**

At 9:02 a manager opens a request for a development database. The page shows seven days. At 9:03 the employee shortens the request to three days. At 9:04 the manager clicks Approve on the original page.

Both durations fit the catalogue policy. Should approval succeed?

The manager made a decision about the terms they saw. The current request describes different terms. ServiceMind should ask the manager to review again. Even a change that looks harmless could matter when approval depends on cost, dates or a second application rule.

## A request has an identity and a revision

The request ID answers “which case?” The revision answers “which terms?” An approval needs both. Define the material fields for this first slice as service code and duration. Changing either creates a new revision. If the manager has already approved, the first implementation requires cancellation and a new request before changing those terms. That keeps the historical decision interpretable. A future amendment workflow can retain the same request identity while requiring a fresh approval.

| Record | What it represents |
| --- | --- |
| Current request | Owner, tenant, state and the revision currently open for decision |
| Request revision | The service and duration associated with those terms |
| Decision | The approved revision, authorised reviewer and decision time |
| Client retry key | The scope of one intended HTTP operation, introduced with receipts in the reliability part |

An approval applies to the revision and never moves to a replacement automatically. A retry key answers a different question. It helps return the result of a completed call. It cannot change what the reviewer saw.

## Compare three designs

**Trust the displayed page.** The UI can disable the button after it detects a change. That makes the experience clearer but leaves a window between the last browser check and the server write. Two tabs can still disagree.

**Lock the request while a manager reads it.** A short database lock can protect a transaction. Human review can take minutes. A separate review lease would introduce expiry, ownership and abandoned-session handling before the book needs those concepts.

**Require an expected revision.** The review response includes the revision it displayed. Approval sends that revision back. The write succeeds only if the request still has the same revision and remains pending. A stale review becomes a recoverable conflict. This is optimistic concurrency. Several people can read in parallel. The database serialises competing decisions at the write boundary.

```mermaid
sequenceDiagram
    participant M as Manager
    participant E as Employee
    participant A as Requests API
    participant D as PostgreSQL
    M->>A: Read request R42
    A->>D: Read current terms
    D-->>A: Pending revision 1, seven days
    A-->>M: Show revision 1
    E->>A: Edit duration to three days
    A->>D: Replace terms and advance revision
    D-->>A: Revision 2 committed
    M->>A: Approve R42, expected revision 1
    A->>D: Change only a pending revision 1
    D-->>A: Zero matching records
    A-->>M: 409, refresh the review
```

*Figure 10.1. The edit commits first. An approval tied to revision 1 cannot change the pending revision 2. Refreshing the review shows the three-day terms before another decision.*

## Put the check where the write happens

The endpoint takes the request ID and expected revision. The entry adapter resolves the authenticated caller and tenant. Validate that the caller is a manager with authority over this request and that they are not approving their own request. A matching revision is a concurrency condition. It does not substitute for authorisation.

Make the condition part of the write. A separate read followed by an unconditional update reopens the same race inside the service. The request module owns the transition and its decision record. If the write matches one pending revision, record the decision in the same transaction. If it matches none, apply the documented response policy without revealing an unauthorised resource. Use a documented 404 for hidden cross-tenant cases and a 409 for a stale or no-longer-pending request that the manager may see.

```text
Proposed write flow
  Verify caller, tenant and resource authority
  Begin transaction
    Change Pending to Approved if the expected revision still matches
    If one row changed, insert the decision for that revision
    Otherwise roll back and re-evaluate visibility before returning a conflict
  Commit
```

Callers can retry after refreshing the review. A repeat of an already applied command must not append a second decision. This chapter can return a conflict on that repeat. A later lab adds request receipts so an authorised retry can recover the original response. When approval starts asynchronous work in chapter 14, stage the fulfilment command in the same approval transaction.

## Walk through the race

1. **Open revision 1.** The client stores the revision it displayed alongside the request ID. The reviewer sees the seven-day terms.
2. **Change the duration.** The employee submits an edit while the request remains pending. Requests commits revision 2 with three-day terms.
3. **Send the old decision.** The browser sends approval for revision 1. The entry adapter verifies the manager and the use case checks resource authority.
4. **Attempt the write.** The database sees a different current revision. The conditional statement writes nothing and the transaction records no decision.
5. **Show the conflict.** Return the documented 409 when the caller may still see the resource. The reviewer must reopen the case and decide on revision 2.

## Acceptance cases for the implementation

| Exercise | Observable result |
| --- | --- |
| Read revision 1, edit to revision 2, approve revision 1 | The response is 409. Revision 2 remains pending with no approval record. |
| Reload and approve revision 2 | The manager can review the new terms. One decision records revision 2. |
| Submit simultaneous approvals from independent connections | One transition commits. The losing attempt creates no second decision. |
| Race cancellation and approval | The committed operation determines the allowed transition. This slice treats post-approval cancellation as a separate command and preserves the approval history. |
| Approve as the requester or an agent acting for the manager | The request remains pending and there is no approval record. |
| Request a decision for another tenant | The response follows the resource-hiding policy and contains no current revision or request details. |

Use independent requests and database connections for race tests. Inspect persisted state and the decision count as well as the response. Returning 409 while still recording an approval is a failing test.

## Try the underlying concept today

The current [onboarding eligibility lab](../../guide/01-onboarding-eligibility.md) demonstrates caller checks and advisory eligibility. The revision write, race tests and database shown in this draft await implementation. Published commands and observed responses will replace the proposed flow once those tests pass.

When you next review a pricing change or permission request, identify the terms the reviewer saw. Could the application approve newer terms while the page still shows the old ones?

[Book contents](../CONTENTS.md) · [Previous · 9. Building the first complete feature with Sinew](../CONTENTS.md) · [Next · 11. Thinking in commands, queries and events](11-thinking-in-commands-queries-and-events.md)
