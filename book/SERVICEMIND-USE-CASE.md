# ServiceMind team onboarding and temporary access

## The request that carries the book

Maya joins the Inventory engineering team next Monday. She asks ServiceMind to prepare contributor access to the team's repository, a standard development workspace, a temporary database, collaboration tools and required training.

> Set me up for the Inventory team before my first pairing session on Monday. I need contributor access to the repository, a standard development workspace and a development database for seven days. Add me to the team tools and assign the starter course. I already have some access from an earlier project. Priya said the onboarding was fine.

This is an umbrella request. Its confirmed plan is P12. The database work is case R42, whose lifecycle the opening implementation develops first. The full plan emerges in Part IV after the reader understands approval, durable work and independent outcomes.

The employee's language hides several questions. Which repository and role? What does Monday mean in the employee's stated time zone? Which access already exists? Does a training assignment establish completion? What exactly did Priya agree to? Which work can proceed before everything is ready?

The assistant proposes catalogue tasks and asks for missing facts. The application resolves identity and permitted catalogue choices, validates task parameters and records an exact reviewable plan. Calendar interpretation remains a proposal until confirmed. It never turns “Priya said” into a signed-in approval.

## Develop complexity in stages

| Stage | Business pressure | What the reader adds |
| --- | --- | --- |
| First operation | A duration must fit catalogue policy. | A small advisory eligibility query through Sinew. |
| Durable decision | Maya reduces seven days to three while Priya's old page is open. | R42, revision-aware approval and a receipt. |
| Interrupted fulfilment | A provider or broker is unavailable. | Outbox, relay, receiving job and reconciliation of the original O7. |
| Full plan | Some tasks depend on completed training and others can proceed. | P12 task identities, prerequisites, human plan approval and truthful partial progress. |
| External collaborator | Daniel needs the same onboarding, with portable evidence from a training issuer. | Separate plan P84 and case R84, selective disclosure and current evidence checks. |
| Amendment or withdrawal | A starter changes team or cancels after some access has been granted. | Explicit replacement authority, targeted compensation and preservation of pre-existing grants. |
| Cohort | Several starters arrive together while inference and providers have different capacity limits. | Queue accounting, tenant isolation, scheduling and measured backpressure. |
| Operations | A changed contract is rejected or a deployment interrupts existing work. | Quarantine, authorised replay, version compatibility and retained operation recovery. |

The progression keeps one product and one business journey. It avoids adding unrelated workloads solely to place another framework API in the book.

## Terms and ownership

P12 and R42 have separate purposes. A plan describes the outcomes needed for onboarding. A resource case holds reviewed terms and the operations that satisfy one task. Linking them must not initiate another allocation.

| Task | Accepted terms | Completion condition | Withdrawal consequence |
| --- | --- | --- | --- |
| repository | Inventory repository and contributor role | Current intended entitlement confirmed and recorded. | Remove only a distinct grant created by this plan where policy permits it. |
| database | R42 at three-day review revision 2 | Current accepted O7 outcome or an authorised replacement. | Target the original resource reference through its recorded release identity. |
| tools | Named Inventory collaboration membership | Membership established or an eligible existing membership confirmed. | Preserve independently required memberships. |
| workspace | Standard profile, employee association and expiry | Workspace usable under current access and training policy. | Revoke or retire only this plan's attributable effect. |
| training | Accepted starter course and assignee | Assignment recorded. | Keep the learning record or withdraw assignment under its own policy. |

Training completion evidence is a prerequisite for repository and workspace access. Assigning a course does not establish completion. The plan remains partially complete while evidence is missing. Internal staff can use an authoritative directory assertion. Daniel presents selected external evidence where that issuer relationship justifies it.

Requests owns cases, plan acceptance and approval. Analysis owns candidates tied to source-input versions. The plan coordinator owns the required-task ledger and launch conditions. Fulfilment owns provider attempts and references. Notifications and Timeline own independent reactions. Each writer retains its outgoing work with its own state.

## Follow the two time scales

Human clarification, approval and training can take days. Keep them in persisted application records with explicit resumable commands. A short allocation or release process begins when its prerequisite is accepted. It can use Sinew's lightweight saga mechanisms with explicitly registered handlers.

Sinew 1.0.0-rc.2 does not supply the general workflow-engine integration described in its workflow design page. The book must not invent one. A later external workflow-engine integration is a separate adapter and versioning decision, requiring its own evidence. The first implementation can use application-owned persisted transitions for the human process.

```mermaid
flowchart TB
    Ticket[Onboarding request] --> Candidate[Assistant proposes catalogue tasks]
    Candidate --> Confirm[Employee confirms missing terms]
    Confirm --> Review[Requests records and reviews plan P12]
    Review --> Ledger[Persisted required-task ledger]
    Ledger --> DB[Database case R42 and operation O7]
    Ledger --> Tools[Team membership task]
    Ledger --> Training[Training assignment]
    Evidence[Current training completion evidence] --> Access[Repository and workspace prerequisites]
    Ledger --> Access
    DB --> Outcomes[Accepted task outcomes]
    Tools --> Outcomes
    Training --> Outcomes
    Access --> Outcomes
    Outcomes --> Status[Partial, blocked or complete]
    Status --> Assistant[Permitted progress explanation]
```

Training assignment has no arrow that claims it automatically creates completion evidence. Evidence may arrive later through an authoritative source. The ledger discovers the now-satisfied prerequisite and issues each original task once under its current policy.

## Demonstrate advanced behaviour through failure

The [Sinew coverage map](SINEW-FEATURE-COVERAGE.md) ties each mechanism to a business requirement, chapter and observable result. It distinguishes what exists upstream from what the ServiceMind companion still has to implement.

Use a fixed set of deterministic simulator controls.

1. Hide the approval response after commit.
2. Hold the broker unavailable while the decision succeeds.
3. Expire a relay claim after the send and before its completion update.
4. Repeat a delivery and change its payload under the original ID.
5. Let cancellation overtake a start instruction.
6. Create a resource, hide its reply and reconcile the original operation.
7. Expire Daniel's evidence during a provider call.
8. Revoke the assistant's grant while its conversation remains open.
9. Present an unsupported contract and inspect authorised recovery.
10. Limit provider capacity during a cohort and account for every accepted task.

A demonstration should retain the same business identities across retries and change one condition per run. Record the user's view, authoritative records and known provider effects. Count completed business outcomes independently of delivered messages or generated tokens.

## Qualify performance without changing the meaning of completion

Use the existing eligibility service for a bounded first-response comparison between JIT and Native AOT. Use separately qualified worker compositions for durable execution. Native compilation of the query cannot establish compatibility of every messaging, identity, model or credential dependency.

The cohort experiment uses the same P12 plan template with separate employee, plan, task and operation identities. Report arrival rate, accepted work, success, block, uncertainty, cancellation and outstanding cleanup. Evaluate inference and provider capacity independently.

A useful result can be that a smaller process starts faster while the provider still controls onboarding time. That finding guides runtime placement and admission policy without implying that one number describes the whole product.

## Source basis

The companion currently uses Sinew 1.0.0-rc.2. The [coverage map](SINEW-FEATURE-COVERAGE.md) cites documentation from that tag. A package upgrade needs a reviewed feature map, compatible examples and new qualification. The roadmap records implementation work separately from the authored design.
