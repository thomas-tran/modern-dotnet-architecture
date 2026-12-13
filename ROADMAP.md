# ServiceMind roadmap

## Deliver the supplied edition

Follow the eight parts and forty chapters in the [proposal](book/PROPOSAL.md) and [contents](book/CONTENTS.md). The [publication plan](book/PLAN.md) defines concept-first explanations, prerequisite handling, diagrams, walkthroughs and review. The current editorial priority is to review Part I against that standard.

## Phase status and evidence

| Phase | Deliverable | Current status | Evidence still needed |
| --- | --- | --- | --- |
| 1 · Editorial foundation | Proposal, contents, principles and writing standard | Documents revised to the supplied structure and latest teaching requirements | Readability review of the revised foundations and consistent application in later chapters |
| 2 · Reference design | Canonical architecture, model, ownership, contracts and decisions | Authored design available | Verification against the complete companion and review of example policy choices |
| 3 · Exemplary chapters | Vertical slices, Clean Architecture and reliable event processing | Chapters 6, 7 and 14 have substantial drafts and verified local examples | Independent technical and educational review before publication readiness |
| 4 · Core manuscript | Vertical slices, modular architecture and events | Parts I and II have drafts. Part III contains drafts and outlines. | Resolve conceptual gaps and write Chapters 12, 13 and 16 in proposal order |
| 5 · Companion implementation | Complete local reference workflow | Advisory eligibility feature exists | Durable submission, approval, cancellation, PostgreSQL transactions and real broker recovery |
| 6 · Advanced manuscript | AI onboarding, SD-JWT, Azure and performance | Drafts, notes and outlines exist | Full chapters and their corresponding evaluated integrations |
| 7 · Technical verification | Integration, failure and benchmark evidence | Selected local examples verified | Complete tagged reference runs and independent reviews |
| 8 · Publication | Technical review, copy-edit, web and print editions | Planned | Rights, release schedule, final formats and resolved review findings |

The previous “complete” phase labels described delivered documents and example checks. The current table makes the remaining editorial and integration work explicit.

## Immediate manuscript sequence

1. Revisit Chapters 1–4 for first-use definitions, business context, diagram explanations, local-lab prerequisites and continuity.
2. Review Chapters 5–10 against the same standard, including the connections between layers, slices, dependency direction and module ownership.
3. Continue Chapters 11–17 in proposal order. Define messaging concepts before presenting their infrastructure and failure mechanisms.
4. Implement the next drafted companion operation and verify its normal and failure outcomes.
5. Expand the advanced parts using the same teaching and verification process.

Existing draft text and technical examples can inform the next chapter. The contents retain a separate status for every chapter so an earlier short draft does not imply finished coverage.

## Companion milestones

| Milestone | Intended result | Acceptance evidence |
| --- | --- | --- |
| 0.1a · Eligibility | Advisory check through Sinew on .NET 10 | Ten supported HTTP cases and home page, matching decision bodies for the tested Windows x64 JIT and AOT builds |
| 0.1b · Lifecycle | Submit, accept terms, edit, approve and cancel | Persisted state, tenant boundaries, self-approval denial, revision conflicts and rollback |
| 0.2 · Delivery | PostgreSQL, RabbitMQ and independent consumers in the local reference design | Approval during outage, recovery without repeated approval, one effect per subscriber, and reconciliation of late provider outcomes |
| 0.3 · AI | Evaluate deterministic and small-model suggestions | Versioned synthetic data, declared scoring, invalid-output handling, latency and resource observations |
| 0.4 · Evidence | Synthetic issuer, holder and verifier exercise | Selected claims, binding, expiry, replay denial and association with the signed-in contractor |
| 0.5 · Agent tools | Permitted status access and denied approval | Server-side resource checks, declaration review and revocation behaviour |
| 0.6 · Azure | First cloud mapping of the verified local workflow | Infrastructure deployment, scoped identities, real messaging, tracing, recovery observations and cleanup |
| 1.0 · Reference edition | Reproducible companion and manuscript | Tagged source, reviewed chapters, version matrix, known limits and publication checks |

## Existing verification record

The local Windows x64 executable checks have passed the documented ten HTTP scenarios and home page for both JIT and Native AOT. The seven-case C# policy listing has compiled and passed with SDK 10.0.116. The printed SQLite lessons have demonstrated rollback, consumer-scoped replay, a stale review and competing approval attempts. Their deliberate mutations detect a missing subscriber effect and a missing revision guard. These are example-specific results.

The generated-source build for Chapter 9 compiled with zero warnings and errors. Part II’s seventeen figures rendered to SVG after its conceptual revision. Further prose edits need a readability review even when the executable listings are identical.

Use the [exemplar guide](book/EXEMPLAR-REVIEW.md) for commands and the [reference architecture](book/REFERENCE-ARCHITECTURE.md) for the target workflow.

## Measurement work to define

The proposal calls for dispatch, Native AOT and end-to-end workflow measurements. Before running them, specify the question, baseline, workload, environment, sampling, outcomes and raw-result format. Existing cohort sizes, concurrency levels, model names and repetition counts are experiment candidates. Actual targets and interpretation must be justified by the question and observed variability.
