# Publication plan

## Revision brief

Deliver the [proposal](PROPOSAL.md) through one continuing ServiceMind journey. The reader can read basic C# and HTTP. Introduce architectural concepts before relying on them and supply each lab's tools, working directory, input and expected observations.

Use the [chapter journey map](CHAPTER-JOURNEY-REVIEW.md) to check what each chapter hands to the next. The [roadmap](../ROADMAP.md) tracks implementation and verification. The [reference-book review](REFERENCE-BOOK-REVIEW.md) records the sources behind the editorial choices and the open reading trials.

## A chapter's work

| Move | What the author supplies | Review question |
| --- | --- | --- |
| Establish the changed condition | An earlier result and a concrete new difficulty. | Why is this chapter needed now? |
| Introduce the concept | Plain definition, relevant vocabulary and one small example. | Can the reader explain it without repeating a pattern name? |
| Explain the mechanism | Trace participants, inputs, records and ordering through a purposeful figure. | What causes the observed outcome? |
| Make the decision | A credible simpler alternative, the chosen constraints and consequences. | Under what conditions would the alternative win? |
| Implement progressively | Dependency-ordered steps, manageable listings and explanation of significant lines. | Can the reader locate where each guarantee is enforced? |
| Verify and interpret | Expected output, one deliberate failure and the explanation of a wrong result. | Does the evidence answer the opening problem? |
| Continue the journey | A concrete result and an unresolved boundary. | What will the next chapter use? |

These are teaching moves, not mandatory repeated headings. A design-decision chapter produces an inspected decision record. A construction chapter produces a running change. An incident chapter lets readers inspect records before revealing the diagnosis.

An unfamiliar term may appear early with the definition needed there. Its primary chapter later develops the mechanism. Do not send readers forward to learn what they need to understand the current example.

## Maintain one history

Use the canonical history in the proposal and [reference architecture](REFERENCE-ARCHITECTURE.md). Write the person, record or action in full when a chapter first brings it into the example. Pair it with the identifier if a lab, figure or later step uses that value. Before an alternate outcome, identify the exact point where its history diverges.

The main case is R42. Seven-day review revision 1 becomes three-day review revision 2. D4 approves that revision, M9 directs O7 and E9 reports the decision. Ref7 is the resulting allocation. K7 releases Ref7 after cancellation. O8 is a separately authorised replacement.

The broader onboarding request is visible from the opening story. Accepted plan P12 is a separately versioned object developed in Part IV. It can reference R42 subject to current reuse policy. Daniel remains R84. A model's source-input version, reviewed terms and operational progress must not share an unexplained revision number.

## Consolidate teaching responsibility

| Chapters | Teaching responsibility |
| --- | --- |
| 2, 5, 8, 32 | Run the browser contract once, organise distinct operations, assemble the Sinew path, then publish and qualify two runtimes. |
| 6, 9 | Express the policy and storage promise, then implement and test concurrency. Print the conditional SQL in 9. |
| 7, 10, 12 | Assign writers, classify directed work and facts and their contracts, then implement producer commitment. |
| 11–15 | Browser receipt, producer transaction, receiver effect, projection recovery and external cleanup. Each investigates a different uncertainty. |
| 16–20 | Label and score, obtain and validate a response, retrieve scoped context, expose capabilities as tools, then account for a plan. |
| 21–24 | Establish identity facts, govern a delegated tool, verify and accept a presentation, then enforce time-bounded evidence. |
| 25–30 | Start local dependencies, test the architecture, map hosts and identity, deploy compatible versions, diagnose an incident and recover retained work. |
| 31–34 | Match timed work, qualify builds, measure equivalent responses and locate the actual capacity limit. |
| 35–38 | Revisit an earlier decision, transfer outstanding ownership, challenge the model in procurement and decide a new access case. |

## Executable lessons and the application

Label the activity before its first instruction.

- A companion lab exercises implemented .NET behaviour through the stated entry path.
- A standalone mechanism lesson tests a narrow property using a small model.
- A design walkthrough follows stated records and expected outcomes for an integration not yet implemented.

Prefer actual handoffs between lessons. The producer model writes a disposable file. The receiver reads that file and extends it. Save fixtures for inference so a reader without a model can still follow validation. Explain the mapping from simplified tables to the target .NET adapter and identify any omitted authority, tenancy or transport behaviour.

Do not claim the continuous application exists because isolated scripts pass. The [roadmap](../ROADMAP.md) records separate milestones for persistent lifecycle, durable transport, provider simulation, model evaluation, agent tools, actual .NET credential verification and Azure deployment.

## The wider product scenario

Use the [ServiceMind use case](SERVICEMIND-USE-CASE.md) and [pinned Sinew feature map](SINEW-FEATURE-COVERAGE.md) when selecting implementation increments. The story begins with the full business need and builds the database operation first. Human waits belong to persisted application state. Do not imply an implemented general workflow-engine integration in the pinned Sinew version. Keep transport, saga, stream and batch qualification explicit.

Develop the standalone ServiceMind desk as a separate solution under `samples/ServiceMind.ServiceDesk` in the same repository. Keep R42 and P12 as the continuous story across the eight parts. The [headset request lab](../samples/ServiceMind.ServiceDesk/guide/03-headset-request.md) is an optional companion exercise after Chapter 15. It asks readers to identify which records prove approval, dispatch and receipt. Use Chapters 7–9 for ownership and stale approval, and Chapters 12–13 for the transaction and retry. Chapter 37 continues to use procurement to test transfer to another business domain.

| Companion increment | Implementation and evidence |
| --- | --- |
| Headset request | Run the onboarding and equipment modules through the same host. Change the headset model, reject approval from the older view, record one dispatch task under retry, and confirm delivery as the requester. Exercise decline and restart. |
| VPN incident and payroll status | Run the [service desk lab](../samples/ServiceMind.ServiceDesk/guide/04-service-desk.md) after Chapter 29. Trace a preserved response clock, restricted work notes, escalation during model outage and approved public updates. Revisit Chapters 14 and 21 for state and authority. |
| Cited knowledge and analyst assistance | After Chapter 22, run the [knowledge and copilot lab](../samples/ServiceMind.ServiceDesk/guide/05-knowledge-copilot.md) through the service desk. Trace the role and article revision checks. Add measured pilot and held-out model results when they are available. |
| Pilot operations | Use the [queue permissions and recovery lab](../samples/ServiceMind.ServiceDesk/guide/06-queue-permissions-and-recovery.md) after Chapters 21 and 30. Connect verified local results to the equivalent Azure pilot checks. Add cloud results to Chapters 27–34 when captured against the matching application and infrastructure revision. |
| Problem, change and configuration | Run the [operations lab](../samples/ServiceMind.ServiceDesk/guide/08-problem-change-cmdb.md) after Chapters 18, 21 and 30. Compare incident correlation with verified root cause, recreate a stale dependency assessment, approve a fresh change revision and examine restored graph and review evidence. |
| Major incident and workflow orchestration | Run the [major incident and recovery lab](../samples/ServiceMind.ServiceDesk/guide/09-major-incident-recovery.md) after Chapters 15, 22 and 30. Compare a diagnosis with the independently reviewed targets, pause execution, restart the web replicas and confirm recovery through the requesters. |
| Enterprise analytics and service levels | Run the [analytics and SLA lab](../samples/ServiceMind.ServiceDesk/guide/10-analytics-sla.md) after Chapters 16, 21, 33 and 34. Compare assigned deadlines, tenant and queue aggregate scopes, conditional recovery risk, held-out synthetic evaluation and measured analytics queries. |
| Business calendars, integrations and remediation | Run the [calendar and remediation lab](../samples/ServiceMind.ServiceDesk/guide/11-business-calendar-integrations-remediation.md) after Chapters 10, 15, 21, 27, 29, 30 and 33. Inspect calendar binding, signed application roles, independent approval, persisted operation identity, separate health evidence and restore verification. |
| Enterprise inventory, discovery and paging | Run the [inventory and paging lab](../samples/ServiceMind.ServiceDesk/guide/12-inventory-discovery-paging.md) after Chapters 10, 13, 21, 27, 29, 30, 33 and 34. Inspect cross-service impact under scoped permissions, discovery source ownership, reviewed reconciliation and durable paging acceptance. |
| Governed AI automation and qualification | Run the [automation lab](../samples/ServiceMind.ServiceDesk/guide/13-governed-ai-automation-and-qualification.md) after Chapters 16, 21, 22, 29, 30, 33 and 34. Trace labelled model comparison, independent promotion, proposal provenance, source withdrawal, fixed provider actions and qualification evidence. |
| Live enterprise pilot qualification | Use the [pilot qualification lab](../samples/ServiceMind.ServiceDesk/guide/14-live-pilot-qualification.md) after Chapters 21 and 27–34. Record deployment-bound evidence with independent review, correlate provider observations, and qualify actual cloud capacity and recovery once the dedicated active subscription is available. |

Run the original onboarding tests and the equipment exercise before tagging companion source. Use the same immutable Git revision for the archive, source links in all three reader formats and the verification record. Record the deployment profile and external dependencies for each exercise.

## Architecture views

Follow the [diagram policy](../publishing/DIAGRAMS.md). Introduce context in 1 and responsibility in 3 before detailed code and message traces. Keep local process boundaries in 25 and Azure hosts and identities in 27. Archify supplies the explorable overview and selected deployment maps. Mermaid remains the sequence and state source. Qualify static SVGs at print and EPUB sizes before replacing existing figures.

## Review and publication

Read each revised batch continuously before copy-editing. Ask whether every chapter introduces a distinct problem, whether each new concept is explained when needed and whether the next activity uses an earlier result. Consolidate related sections and retain useful depth.

Check figures for semantic accuracy as well as rendering. A release diagram must expose compatibility. A benchmark diagram must expose the timed boundary. A task graph must show prerequisites. Describe figures so the argument remains intelligible without colour.

Run printed code and commands with recorded versions. Check expected negative outcomes and retained records. Rebuild HTML, tagged PDF and EPUB, verify navigation and inspect representative code and diagrams. [Publication build guide](../publishing/README.md)

An independent technical reader should execute the core journey and explain why each record exists. An editorial reader should challenge a choice and follow the worked response. Complete the resulting fixes before making a publication-ready claim. Rights, final edition metadata and release timing remain publication decisions.

## Companion and edition conventions

Use C# and .NET for executable application and mechanism exercises, PowerShell 7 for shell commands and verification, and Python for publishing and manuscript checks. Keep each published measurement with its actual harness, environment and raw samples.

Use the feature, docs, bug or chore branch prefixes. Keep editorial planning and milestone status outside the standalone reader edition.
