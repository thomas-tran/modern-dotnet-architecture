# ServiceMind roadmap

## Direction

Deliver the eight parts and forty chapters in the [proposal](book/PROPOSAL.md). The [publication plan](book/PLAN.md) defines the teaching progression and implementation sequence. The [chapter journey review](book/CHAPTER-JOURNEY-REVIEW.md) and [second developmental review](book/SECOND-DEVELOPMENTAL-REVIEW.md) are the current revision brief.

The complete manuscript is a draft. The next edition must connect its explanations to a continuous local application and replace repeated experiments with progressively deeper work. Chapter count and successful format checks do not establish publication readiness.

## Product demonstration

The [expanded use case](book/SERVICEMIND-USE-CASE.md) follows a deadline-bound team-onboarding request. The database R42 is the first task developed in the narrative; its eligibility slice is implemented. P12 later coordinates repository, tools, workspace and training outcomes. The [Sinew feature map](book/SINEW-FEATURE-COVERAGE.md) assigns core and optional advanced demonstrations and records unsupported features in the pinned release.

## Revision and implementation milestones

| Order | Milestone | Current position | Acceptance |
| --- | --- | --- | --- |
| 1 | Editorial direction | Proposal and plans revised for distinct chapter outcomes, canonical history and cumulative lessons. | Outcomes assigned to all forty chapters. Practical gaps retained explicitly. |
| 2 | First narrative batch | Chapters 13–17 rewritten, with continuity and duplicate-listing corrections in eleven other chapters. | Receipt, producer, consumer, projection and cleanup chapters each add a new decision. Connected printed lessons and their deliberate failures pass. |
| 3 | Persistent .NET lifecycle | The loopback Requests API now persists the SQLite lifecycle and stages outgoing work. HTTP acceptance covers stale and competing reviews, denial, cancellation and a restart. | Submit R42, confirm and edit terms, reject stale approval, accept current review, persist cancellation and maintain tenant and self-approval rules. |
| 4 | Local durable journey | PostgreSQL and RabbitMQ dependency recipe verified separately. Application integration remains open. | Joined transaction, relay, separate subscriber effects and a provider simulator. Recover approval during outage and reconcile cancellation with late success. |
| 5 | Remaining core manuscript | Parts I–III have full drafts. Repeated tours and code need consolidation against the application. | One home for each full listing, consistent state and identifiers, normal-entry walkthroughs and interpreted failure observations. |
| 5a | AI chapter journey | Chapters 18–23 revised around one candidate, clarification, scoped sources, P12 and delegated reads. | Printed lessons, saved-response handoff, nine-case C# grant table and bounded recorded tool loop. Live-model and durable-agent integration remain milestones 6–7. |
| 6 | Model evaluation | Rules fixture and application-side validation lessons exist. No completed local-model comparison. | Frozen synthetic labels, pinned candidate and runner, saved responses, raw quality/resource observations and an explicit adoption decision. |
| 7 | Working agent | Five-task accounting and scoped-tool designs exist. | Separate P12, reuse check for R42, proposal and clarification interaction, restricted status tool, denied approval and current revocation. |
| 7a | Advanced feature demonstrations | Pinned capability map authored. ServiceMind integrations remain open. | Scheduled reminders and expiry, a bounded saga test, cancellable progress streaming, manifest changes and quarantine recovery. Cohort, ordering, batch and encryption extensions have separate qualification. |
| 8 | .NET credential integration | Pinned .NET issuer/holder/verifier, disclosure digest and SQLite acceptance lessons pass separately. Authenticated account binding and durable integration remain open. | Synthetic issuer/holder/verifier, minimum claims, changed disclosure rejection, holder/account association, replay denial and evidence expiry. |
| 9 | Azure deployment | Messaging, five identities and scoped-role Bicep compile. An inactive OIDC preview workflow is supplied. Hosts, database, network qualification and a full deployment remain open. | Explained Bicep and pipeline files, compatible rollout, scoped grants, messaging recovery, tracing and cleanup. |
| 10 | Operational chapters | Diagnostic and restore histories are drafted. | One real release record carried through a sandbox incident and recovery. Preserve original outstanding effects after restore. |
| 11 | Performance | Eligibility JIT/AOT parity and first-response samples recorded. Dispatch and complete workflow experiments are open. | Equivalent-work comparison, raw samples, correct success accounting and a provider-limited scaling experiment. |
| 12 | Closing chapters | Chapters 37–40 revised around projection migration, O7 ownership transfer, budget-before-order and shared-access cancellation. | Test original decision triggers, preserve pending and cleanup state during cutover, and solve a new access-cancellation case. |
| 13 | Publication | Offline HTML, tagged PDF and EPUB builds include authored descriptions for every figure. Independent review and final publication decisions remain. | Reviewed manuscript, reproducible companion, checked layouts and navigation, final metadata and resolved findings. |

Milestones state dependencies and evidence, with no invented delivery dates. Design the next feature and its expected outcomes before implementation. Revise the corresponding chapter against what actually runs.

## First Requests implementation

Build the loopback Requests API as a separate .NET host so the existing eligibility benchmark retains its stateless workload. Use Sinew commands and queries at the entry boundary and one SQLite database owned by Requests. The synthetic actor header has a closed set of accounts and tenants. It exists for local exercises.

Implement intake, scoped read, confirmation of complete database terms, approval and cancellation. A caller supplies a stable case ID for intake and reuses that ID on a retry. Preserve the original ticket and store each accepted set of terms separately. Approval compares the requested revision with the current one inside the transaction that records the decision. Commit the allocation instruction and approval fact with the decision, leaving them available for a later relay. Cancellation retains the approval and writes a cancellation instruction when there is an existing allocation obligation.

Exercise an initial seven-day request, three-day revision, rejection of an old revision, denied agent and cross-tenant calls, and a restart before rereading approval and cancellation. Use simultaneous approvals to establish that only one decision commits. Exact broker delivery and provider recovery belong to the next milestone.

## First batch scope

The completed first manuscript batch corrects Maya's history and removes duplicated implementation from early chapter previews. Chapters 13–17 follow the same approval through a lost HTTP response, retained outgoing messages, receiver commitment, delayed projections and compensation.

The SQLite producer and consumer lessons share a disposable database file. Their results establish the local properties exercised by those scripts. They do not qualify PostgreSQL isolation, broker acknowledgements, authenticated application entry paths or provider effects.

After this batch, implement the persistent .NET lifecycle and durable local journey. Use their evidence to deepen the remaining core chapters, then complete AI, protocol and Azure tracks.

## Existing evidence

| Artefact | Observed scope |
| --- | --- |
| Eligibility host | Home page and ten HTTP cases passed on recorded Windows x64 JIT and Native AOT builds, with matching decision bodies. |
| Plain C# approval lesson | Seven policy cases compiled and passed with the recorded .NET SDK. |
| Concurrency lesson | SQLite stale review, competing approval, rollback and a mutation removing the revision guard. |
| Messaging lesson before this revision | SQLite producer rollback and subscriber-scoped replay. The revised cumulative exercises require their own run. |
| Other mechanism lessons | Contract compatibility, suggestion shape, permission-filtered retrieval, task accounting, disclosure digest, guarded challenge consumption and backlog arithmetic. |
| Local dependency recipe | PostgreSQL connectivity, RabbitMQ application readiness and restart recovery in an isolated Compose proof. |
| First-response timing | Twelve pairs per build on one recorded Windows x64 machine, with raw sample order and executable hashes. |
| Reader formats | Previous edition passed chapter/navigation, diagram and PDF checks and EPUBCheck. Rebuilt editions need fresh verification after material moves. |

The [exemplar guide](book/EXEMPLAR-REVIEW.md) and [publication guide](publishing/README.md) give repeatable commands. Individual results do not extend to integrations absent from the application.

## Publication decisions still open

Final edition package versions, a selected evaluated model and minimum hardware, Azure sizing, adopted service objectives, rights, release metadata and publication timing remain to be resolved from the relevant evidence.

Keep review reports and implementation status outside the reader edition. Publish explanations of tested conditions where they help readers interpret an example. The manuscript becomes ready through technical and educational review followed by corrected proofs.

## First journey revision evidence

On 14 December 2026, the outline and local-link check passed for eight parts and forty chapters. The connected producer and consumer lessons passed with one saved file, including receiver rollback, repeat delivery, independent subscriber effects, equivalent operation reuse and conflicting payload rejection. Deliberate removal of subscriber scope and early producer commit failed as expected. The existing C# policy, concurrency mutation, remaining Python lessons and both Windows x64 eligibility builds also passed.

The rebuilt offline HTML, tagged PDF and EPUB contain forty chapters and eighty-two figures. Representative revised diagrams and code were inspected. EPUBCheck passed without errors or warnings. The expanded product scenario and pinned Sinew capability map are authored designs. Full durable application, agent, protocol and Azure integrations remain open milestones.

## Diagram direction

The [diagram policy](publishing/DIAGRAMS.md) adds explicit context, logical architecture, local and Azure deployment views. The Archify companion overview passed nine deterministic artifact checks and browser containment at four desktop sizes, followed by light/dark inspection. Its JSON and HTML are stored together. A print-sized export remains a separate qualification. Existing Mermaid execution and state figures remain reproducible sources for the reader formats.

## AI journey verification

The revised Chapters 18–23 passed the outline and local-link check. The runner compiled the C# grant lesson with one allow and eight denials, consumed Chapter 19's saved JSON through Chapter 20's file path, and ran the scoped retrieval and bounded recorded-tool lessons. Existing producer/consumer mutations, concurrency, other printed lessons and JIT/AOT HTTP parity also passed. The PowerShell runner example passed syntax parsing. No live-model quality or latency result is claimed.

The updated HTML, tagged PDF and EPUB contain forty chapters and eighty-two figures. Representative Part IV diagrams and the C# listing were inspected. EPUBCheck reported no errors or warnings. The Archify companion has its own deterministic and browser receipt, separate from static reader-edition verification.

## Chapters 24–40 journey revision

On 14 December 2026, all seventeen chapters were rewritten against the unchanged proposal titles and order. Identity adapters lead into Daniel's selected evidence, the actual .NET protocol listing, one-time local acceptance and expiry. Environment, Azure, release, diagnosis and restore chapters carry retained operations through progressively stronger failure boundaries. Measurement separates matched dispatch work, qualified runtime composition, recorded startup and downstream-limited scaling.

The final chapters develop a history projection, an independent Fulfilment-owner cutover with uncertain O7, a procurement prerequisite and a new cancellation case with pre-existing and shared grants. Every chapter has an explained sequence diagram and numbered walkthrough. New infrastructure source is a messaging foundation, not a complete application deployment.

The manuscript runner passed JIT/AOT HTTP parity, all printed C# and Python lessons, the new SdJwt.Net protocol checks and the existing deliberate concurrency and transaction mutations. Bicep 0.43.8 compiled the supplied foundation. Authenticated credential enrolment, full local durable workflow, model evaluation, actual cloud deployment and cutover/recovery experiments remain the separate milestones above.

The revised edition passed the chapter-order and local-link checks, printed-source comparisons, Compose configuration validation and manual-workflow YAML parsing. The offline HTML, tagged PDF and EPUB were rebuilt with forty chapters and eighty-two figures. EPUBCheck reported no errors or warnings. Representative credential, deployment, measurement and closing pages were inspected; three overly wide diagrams were changed to portrait layouts and proofed again.


## Whole-book editorial and visual pass

The [whole-book review](book/WHOLE-BOOK-REVIEW.md) records all forty chapter dispositions, primary teaching homes and release gates. Chapters 3–11 have been consolidated around distinct reader outcomes. The AI intake branch explicitly rejoins the main history, and P12 cancellation respects current case ownership and other active uses. Six new explanatory figures cover versions, retries, delegated permission, expiry, restore and cleanup ownership; three redundant early figures are removed.

The continuous application, live-model evaluation, authenticated evidence association and full cloud integration remain separate implementation gates. The new edition passed the printed lessons, contract parity, outline/local-link checks and source comparisons. HTML, tagged PDF and EPUB were rebuilt with forty chapters and eighty-five figures; EPUBCheck reported no errors or warnings. The PDF contains 281 pages and selected revised figures were proofed. See the review for scope and open release gates.


## First-reader rehearsal

The [first-reader review](book/FIRST-READER-REVIEW.md) records notation, terminology and exercise setup corrections. Reader contents no longer carry author status. ER relationships distinguish a pending instruction from a materialised receiving job. The backlog lesson now rejects a non-draining configuration and its negative case has a bounded check.

A separate source directory passed SDK startup, the home page, ten HTTP cases and the printed PowerShell request. File-based C# and Python lessons, connected saved files and model-free candidate validation also passed. This uses the available SDK/package caches, not a clean operating-system installation. Independent reader testing, full integrations and publication of a matching companion revision remain release gates.


## Reader language direction

Use C#/.NET for executable application and mechanism lessons, and PowerShell 7 for setup, HTTP checks and operational automation. Follow the [.NET example migration](book/DOTNET-EXAMPLES-PLAN.md) before revising the printed listings. Python remains an authoring-tool dependency only. Preserve behaviour and measured provenance while removing the reader language detour.

## .NET reader examples completed

The reader-language migration supplies ten C# mechanism lessons, shared Microsoft.Data.Sqlite helpers, PowerShell verification and fresh PowerShell startup observations. The printed source is checked against the companion. Historical Python measurement evidence remains attributed to its original harness; Python is needed only for authoring tools. Full PostgreSQL/Sinew transport integration, live-model evaluation, authenticated credential enrolment, cloud qualification and independent review remain open.
