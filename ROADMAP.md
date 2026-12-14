# ServiceMind roadmap

## Deliver the supplied edition

Follow the eight parts and forty chapters in the [proposal](book/PROPOSAL.md) and [contents](book/CONTENTS.md). The [publication plan](book/PLAN.md) defines concept-first explanations, prerequisite handling, diagrams, walkthroughs and review. The proposal has been reassessed against the complete manuscript, with a defined reader outcome for every part and distinct responsibilities for chapters that overlap.

## Phase status and evidence

| Phase | Deliverable | Current status | Evidence still needed |
| --- | --- | --- | --- |
| 1 · Editorial foundation | Proposal, contents, principles and writing standard | Documents revised to the supplied structure and latest teaching requirements | Readability review of the revised foundations and consistent application in later chapters |
| 2 · Reference design | Canonical architecture, model, ownership, contracts and decisions | Authored design available | Verification against the complete companion and review of example policy choices |
| 3 · Exemplary chapters | Vertical slices, Clean Architecture and reliable event processing | Chapters 6, 7 and 14 have substantial drafts and verified local examples | Independent technical and educational review before publication readiness |
| 4 · Core manuscript | Vertical slices, modular architecture and events | Parts I–III have full-coverage manuscript drafts. | Complete depth, readability and integration review in proposal order |
| 5 · Companion implementation | Complete local reference workflow | Advisory eligibility feature exists | Durable submission, approval, cancellation, PostgreSQL transactions and real broker recovery |
| 6 · Advanced manuscript | AI onboarding, SD-JWT, Azure and performance | Parts IV–VIII have full-coverage manuscript drafts | Further depth review and the corresponding evaluated integrations |
| 7 · Technical verification | Integration, failure and benchmark evidence | Selected local examples verified | Complete tagged reference runs and independent reviews |
| 8 · Publication | Technical review, copy-edit, web and print editions | Planned | Rights, release schedule, final formats and resolved review findings |

The previous “complete” phase labels described delivered documents and example checks. The current table makes the remaining editorial and integration work explicit.

## Complete manuscript and next verification

All forty chapters now have draft text in the exact proposal order. Chapters 11–40 define their subjects before the ServiceMind scenario and include a numbered walkthrough, sequence diagram and worked exercise. The whole-book revision contains approximately 90,000 whitespace-delimited words across the forty chapters, including code and diagrams. It is within the proposal's 90,000–120,000-word planning range. The [editorial review](book/EDITORIAL-REVIEW.md) records the chapter-level changes. Independent technical review, integration qualification and publication layout review remain required.

The next implementation remains the drafted local lifecycle and durable-delivery milestones below. Planned model, credential, cloud and performance experiments must acquire their own evidence before being described as observed results. Full chapter coverage does not establish publication readiness.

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

## Remaining-parts verification on 14 December 2026

The complete edition-order and local-link check passed for eight parts and forty chapter drafts. All seventy-eight chapter diagrams rendered to SVG. The printed Python lessons for contract evolution, suggestion validation, onboarding task accounting, disclosure digests and backlog arithmetic executed successfully. Existing eligibility, policy, concurrency and messaging exercises also passed. The printed Compose configuration passed Docker Compose validation without starting its services. Live inference, protocol integration, PostgreSQL races, Azure deployment and benchmark results remain unverified application milestones.

## Whole-book editorial verification on 14 December 2026

All forty chapters were revised while preserving the exact proposal titles, part names and sequence. The chapter-level [editorial review](book/EDITORIAL-REVIEW.md), [reading guide](book/READING-GUIDE.md) and [glossary](book/GLOSSARY.md) record the conceptual and teaching improvements.

The expanded outline check passed proposal order, forty headings, local links, sequential figure captions, balanced code fences, sequence-diagram coverage, numbered walkthroughs and unique section headings. All seventy-eight chapter figures rendered to SVG in a fresh local browser proof. The corrected agent, credential and Azure views were also inspected visually.

The manuscript exercise runner passed the seven-case C# policy, SQLite messaging and concurrency lessons, both deliberate failure mutations and the five standard-library lessons. Both existing Windows x64 artifacts passed the home page and ten HTTP scenarios with matching decision bodies. Application source was unchanged in this editorial pass. No new live model, protocol, PostgreSQL, broker, Azure or benchmark results are claimed.

The chapters remain Draft pending integration qualification, independent technical review, copy-editing and web/PDF/EPUB layout checks.

## Reader edition verification on 14 December 2026

The full reader edition can be built as offline HTML, tagged PDF and EPUB from a single source. The automated check verifies all forty chapter destinations, figure counts and print bookmarks. EPUBCheck passed with zero errors or warnings. Use the [build instructions](publishing/README.md) to repeat the checks.

The guarded credential acceptance lesson exercises wrong-account, expiry, rollback, replay and stale-revision outcomes in SQLite. The executable tests and Windows x64 JIT and Native AOT HTTP parity checks passed. Chapter 28's isolated Compose stack passed PostgreSQL connectivity and RabbitMQ application readiness, then returned to healthy after restart. Chapter 35 reports twelve paired fresh-process timings per build with the raw observations and artifact hashes.

This is a review edition. The remaining proposal gates include independent technical sign-off, author approval of release metadata and rights, and evidence for companion integrations. The live Sinew durable workflow, local model evaluation, protocol-level SD-JWT verification, Azure deployment and complete-workflow measurements remain distinct milestones.

## Structural editorial pass on 14 December 2026

The eight parts and forty chapter names remain in their original order. The [revised proposal](book/PROPOSAL.md) explains why the order teaches each dependency before it is needed and assigns one primary job to overlapping chapters. The [editorial review](book/EDITORIAL-REVIEW.md) records the key changes and remaining evidence.

The chapters now distinguish Maya’s R42 from Daniel’s R84, connect storage and delivery failures to the right recovery owner, and bring the verified local lessons together in the final walkthrough. The retrieval exercise now runs as part of the manuscript checks. The end-to-end workflow, live inference, protocol verifier and Azure integration remain separately scoped design walkthroughs.
