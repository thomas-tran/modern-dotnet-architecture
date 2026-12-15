# ServiceMind roadmap

ServiceMind starts with Maya's database request and grows into a multi-task onboarding plan. The [publication proposal](book/PROPOSAL.md) fixes the reader journey. The [publication plan](book/PLAN.md) sets the manuscript and verification standard. The [use case](book/SERVICEMIND-USE-CASE.md) and [Sinew feature map](book/SINEW-FEATURE-COVERAGE.md) guide implementation.

## What runs today

| Area | Evidence |
| --- | --- |
| Full onboarding demo | Local browser and API exercise Maya’s five-task plan, Priya’s revision-aware approval, lost provider reply, assistant revocation, cancellation, expiry and Daniel’s verified training evidence. .NET and Docker runs preserve records across restart. [Demo guide](guide/02-servicemind-demo.md) |
| Broker-backed staff and contractor workflows | Separate .NET web and worker processes use PostgreSQL and RabbitMQ through Sinew. Signed identities, Moodle REST and SD-JWT evidence, recovery, cancellation, expiry and restart passed against local fixtures. [Local verification](docs/servicemind/LOCAL-PRODUCTION-VERIFICATION.md) |
| Eligibility | Synthetic caller and advisory duration checks over HTTP. The Windows x64 JIT and Native AOT builds passed the same ten cases and home page check. [Eligibility lab](guide/01-onboarding-eligibility.md) |
| Persistent Requests | SQLite-backed intake, term revisions, approval and cancellation through a separate .NET host. Tests cover stale and competing approvals, caller denial and restart recovery. Approval commits the decision and outgoing work together. [Requests API](src/ServiceMind.Requests/README.md) |
| Reliable messaging mechanisms | Connected SQLite producer and consumer lessons demonstrate rollback, replay, independent subscriber effects and conflicting-payload rejection. Deliberate early commit and shared inbox faults fail as expected. [Lesson suite](src/ServiceMind.Lessons/README.md) |
| AI and digital trust exercises | Saved candidate validation, scoped retrieval, five-task accounting and bounded recorded tool use. The pinned SD-JWT protocol exercise verifies selective presentation and rejects invalid proofs. The SQLite challenge lesson separately tests receipt acceptance. [Companion exercises](book/EDITION-NOTES.md) |
| Local and Azure foundations | Chapter 28's PostgreSQL and RabbitMQ recipe was verified separately. The Azure messaging and identity Bicep foundation compiles and has a manual preview example. [Azure foundation](infra/azure/README.md) |
| Performance | The PowerShell startup run records 12 paired first-response samples per executable, the environment and executable hashes. [Raw measurements](benchmarks/startup-powershell-observations.json) |
| Reader formats | HTML, tagged PDF and EPUB cover all 40 chapters with 85 authored figure descriptions. The format checks and EPUBCheck passed. [Publishing guide](publishing/README.md) |

## Remaining implementation

| Order | Milestone | Acceptance |
| --- | --- | --- |
| 1 | Production provider qualification | Exercise the pilot GitHub team, Entra groups, Azure Virtual Desktop, dedicated PostgreSQL server, and Moodle course with the intended identities. Check access, exact database cleanup, shared grant preservation and provider timeout recovery. [Production plan](docs/servicemind/PRODUCTION-PLAN.md) |
| 2 | Model evaluation | Compare the rules baseline with a pinned local model on labelled synthetic cases. Retain prompt, responses, quality and resource observations, including usable drafts and failures. |
| 3 | Working onboarding agent | Run P12 with five independently tracked tasks and an R42 reuse check. Demonstrate proposal, clarification, human approval, restricted status reads, and denied or revoked access. |
| 4 | Advanced Sinew demonstrations | Qualify scheduled reminders and expiry, a bounded saga, cancellable progress streaming, manifest changes and quarantine recovery. Measure cohort load and evaluate ordering, batch and encryption where the use case requires them. |
| 5 | Credential issuer qualification | Verify a real training issuer, holder and contractor account mapping. Test expiry during provisioning and rehearse issuer key rotation. |
| 6 | Azure deployment and recovery | Deploy the hosts, database and network in a sandbox. Test scoped identity, schema compatibility, messaging recovery, tracing and teardown. Carry the same deployment through an incident and restore. |
| 7 | Application and workflow performance | Compare equivalent dispatch work and measure accepted, completed, blocked and uncertain cohort work under provider limits. Record raw samples, recovery and the evidence that would reopen the sizing decision. |
| 8 | Evolution | Rehearse projection migration and execution cutover with pending and cleanup work. Recheck the original design decision using measured evidence. |

Link every completed milestone to the chapter where a reader can reproduce its result. Use the [companion verification script](scripts/Test-Companion.ps1) for the existing mechanism exercises and [Requests acceptance script](scripts/Test-Requests.ps1) for the local lifecycle.

## Publication gates

Run an independent .NET reader through the continuous workflow and use their findings to revise the explanations. Include a short trial that asks the reader to explain the stale approval, the delayed Timeline, and the original operation lookup. Ask a second reader to apply the service-boundary decision in Chapters 4 and 38 after changing release ownership. [Reader trial rationale](book/REFERENCE-BOOK-REVIEW.md)

Deliver matching companion source, check the final reader formats and resolve review findings. Confirm release versions, publisher metadata, manuscript rights and the publication date before distribution.
