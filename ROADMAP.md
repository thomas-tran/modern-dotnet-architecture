# ServiceMind roadmap

## Completed editorial phases

| Phase | Status | Deliverable and acceptance evidence |
| --- | --- | --- |
| 1 · Editorial foundation | Complete | The [proposal](PLAN.md) and [publication plan](book/PLAN.md) define the audience, eight-part edition map, chapter standard, reader outcomes and mapping from the 32 current chapters. |
| 2 · Reference design | Complete | The [canonical design](book/REFERENCE-ARCHITECTURE.md) identifies the writer of each fact, state transitions, trust boundaries, local transactions, message destinations and six architecture decisions with alternatives. |
| 3 · Exemplary chapters | Complete for technical-review handoff | The [review guide](book/EXEMPLAR-REVIEW.md) links the three full chapters, their seven diagrams and executable examples. The reproducibility check runs the printed C# and Python listings. |

On 13 December 2026 the exemplar checks ran locally from a fresh source snapshot on Windows x64 with .NET SDK 10.0.116 and Python 3.14.5. Both newly published executables passed ten HTTP cases and the home page check with matching decision bodies. Seven approval cases passed. The SQLite exercise demonstrated rollback and consumer-scoped replay, and changing the inbox key reproduced the expected missing subscriber effect. The three reference figures, seven exemplar figures and the contractor evidence sequence rendered to SVG.

The Part I foundations revision is available in the [contents](book/CONTENTS.md). The wider Phase 4 core manuscript remains in progress. Phases 5–8 are planned. Phase 5 covers the PostgreSQL and RabbitMQ application. Independent technical review and final publication are tracked in Phases 7 and 8.

## Editorial and implementation sequence

| Phase | Manuscript deliverable | Evidence for completion |
| --- | --- | --- |
| 1 · Editorial foundation | Proposal, eight-part edition map, audience and chapter standard | Reader paths and migration from the 32 working chapters in the [publication plan](book/PLAN.md) |
| 2 · Reference design | Capability owners, revision and approval rules, message destinations and trust boundaries | A reviewer can identify the writer of each fact and the transaction that creates each obligation |
| 3 · Exemplary chapters | Expanded chapters 5, 7 and 10, under their existing paths | Walkthroughs, multiple views, alternatives, source excerpts and failure exercises ready for technical review |
| 4 · Core manuscript | Expand the remaining features and events chapters around the approved design | Competing designs, contract evolution and cancellation have explicit acceptance cases |
| 5 · Local implementation | Milestones 0.1b and 0.2 below | Clean checkout demonstrates rollback, delayed delivery, independent subscribers, replay and one intended allocation |
| 6 · Advanced manuscript and companion | AI onboarding, external training evidence, Azure and runtime experiments | Draft each scenario first, then run the corresponding milestone with fixtures, local services or a disposable Azure environment |
| 7 · Technical verification | Review diagrams, source snippets, generated routes, credentials and benchmark claims | Independent reviewers can reproduce results using a tagged snapshot |
| 8 · Publication | Copy-edit, accessibility and rights review, web, PDF and EPUB, corrections process | Test navigation, code wrapping, figure legibility and setup from the release tag |

## Delivery milestones

| Milestone | Deliverable | Acceptance evidence |
| --- | --- | --- |
| 0.1a | Onboarding eligibility lab | Run the same decision through Sinew on .NET 10 and Native AOT. A forged approval in a ticket cannot grant access. Exercise limits, invalid input and manual review. |
| 0.1b | Request lifecycle | Submit, edit, approve and cancel a revision. Verify tenant isolation and prevent self-approval. |
| 0.2 | Durable delivery | Compose starts PostgreSQL, RabbitMQ and the web app. Interrupt delivery after approval. Commit one decision and two outgoing records. Pause Timeline while Notifications and Fulfilment progress. Recover one logical operation despite retries and late replies. |
| 0.3 | Local intelligence | Run a labelled evaluation set through a fixture, rules and a local model. Report latency, memory, extraction accuracy and abstentions. |
| 0.4 | Contractor evidence | A local issuer, holder and verifier prove training without disclosing exam scores. Test expiry, binding, replay and account mismatch. |
| 0.5 | Agent governance | Register a constrained assistant, review the route manifest, revoke access and demonstrate denials. Evaluate optional delegation separately. |
| 0.6 | Azure | Deploy and remove an isolated sandbox. Test managed identities, real Service Bus, PostgreSQL, tracing, backups and cost. |
| 1.0 | Reference edition | Reproduce each milestone from a clean checkout, verify diagrams, audit dependencies and publish results and remaining limits. |

## Evidence for the three exemplary chapters

| Chapter | Verified exercise | Next integration evidence |
| --- | --- | --- |
| 5 · Vertical slices | The existing Windows x64 JIT and Native AOT eligibility apps each passed the ten HTTP scenarios and home page check. | Persist a case and retry receipt in one transaction, then recover a lost response. |
| 7 · Clean Architecture | The standalone decision table compiled and passed seven cases with SDK 10.0.116. | Race approval against an edit and revocation using independent PostgreSQL connections. |
| 10 · Event-driven processing | The Python and SQLite exercise rolled back an interrupted approval, then recorded one effect for each consumer after redelivery. Changing the inbox key to message alone reproduced the expected assertion failure. | Run the independent subscriber drill against the real Sinew relay and RabbitMQ transport. |

## Current manuscript navigation

Refer to the [annotated contents](book/CONTENTS.md) for the teaching goals, figures and exercises. The [chapter 8 draft](book/chapters/08-approval-revisions.md) defines the next request-lifecycle acceptance criteria.

| Working part | Chapters |
| --- | --- |
| I · Foundations | 01 The architecture behind a simple request · 02 Understanding the forces that shape software architecture · 03 Introducing ServiceMind, our reference application · 04 Choosing an architecture for a greenfield .NET application |
| II · Features | 05 Submit a request · 06 Tenant queries · 07 Approval policy · 08 Revision and access tests |
| III · Reliability | 09 Commands and facts · 10 Broker outage · 11 Duplicate deliveries · 12 Late provider replies |
| IV · Local AI | 13 Rules baseline · 14 Small model evaluation · 15 Permitted retrieval · 16 Bounded agent tools |
| V · Identity | 17 Directory or credential · 18 Selective disclosure · 19 Holder binding · 20 Expired evidence |
| VI · Azure | 21 Web and worker hosts · 22 Infrastructure as code · 23 Recovery drills · 24 Cost and boundaries |
| VII · Performance | 25 Generated dispatch · 26 Native AOT · 27 JIT comparison · 28 Bulk onboarding · 29 Consumer scaling · 30 AI cost · 31 Failure injection · 32 Capacity planning |

## Performance experiments

- Compare direct and dispatched calls with identical business work. Account for authorisation and allocation separately.
- Alternate 30 fresh starts of the same self-contained JIT and AOT eligibility app. Measure time to first successful request, published size and idle and peak RSS. Compare warm latency percentiles, errors and throughput at 1, 16 and 64 clients.
- Simulate 10, 100, 1,000 and 10,000 starters with five tasks each. Stop the broker for 60 seconds. Track pending age, completed cases, duplicate effects and time to drain.
- Evaluate live inference separately. Record exact model, hardware, OS, runtime, package lock, code revision, test data and raw results. A binary that starts successfully is evidence of compatibility only.

Azure is the first cloud target. Consider AWS and Google Cloud after validating a second provider against the same contracts. Milestone 0.1a has passed its Windows x64 compatibility check. The lab chapter records the result. Performance experiments and later milestones remain planned.
