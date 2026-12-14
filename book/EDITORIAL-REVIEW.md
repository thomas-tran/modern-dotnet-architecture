# Whole-book editorial review

Reviewed on 14 December 2026 against the authoritative [proposal](PROPOSAL.md), the [publication plan](PLAN.md) and the [canonical reference design](REFERENCE-ARCHITECTURE.md).

## Editorial judgement

The draft had complete coverage but uneven depth. The strongest implementation chapters developed their decisions through code and failure cases. Many later chapters introduced a subject and listed a target design without enough explanation of the mechanisms, acceptance records or alternatives. Supporting vocabulary also appeared too late in places.

This revision changes all forty chapters. It preserves the exact eight parts, chapter titles and reading order. The chapter manuscripts now contain approximately 90,000 whitespace-delimited words, including code and diagrams, compared with approximately 70,900 before this review. Word count is a scope indicator rather than a publication gate.

The main architectural argument is now more explicit. Vertical slices organise intentions. Selective dependency inversion protects stable rules. Modules own state. Commands assign required work and events expose established facts. AI proposes bounded interpretations. SD-JWT contributes selected external evidence under a verification policy. Neither AI output nor a signed claim replaces human approval or current execution authority.

## Chapter-level findings and revisions

| Chapter | Weakness addressed | Revision |
| --- | --- | --- |
| 1 | Foundational storage and identity vocabulary arrived after the story needed it. | Defined account, tenant, record, database, transaction and commit before the request. |
| 2 | Quality scenarios relied on unexplained endpoint and execution terms. | Added HTTP, endpoint, process, worker and dependency context. |
| 3 | Synthetic callers could be mistaken for real authentication. | Explained the lab boundary, tools and the three independent response checks. |
| 4 | Architectural styles could read as competing templates. | Separated slice organisation, module ownership, deployment and dependency direction. |
| 5 | Change analysis lacked a compact worked comparison. | Traced a team display field and a current-assignment rule to different owners and tests. |
| 6 | Slice structure could be reduced to folder layout. | Added observable contract review and a duplicated-policy counterexample. |
| 7 | The three architectural approaches needed an explicit fit assessment. | Explained their distinct responsibilities and the conflicts caused by mechanical templates. |
| 8 | Shared infrastructure could imply shared authority. | Worked through direct table access and an invalid readiness shortcut. |
| 9 | Access denial and unfavourable business results needed firmer separation. | Traced caller-kind denial, policy denial and the duration verdict as separate decisions. |
| 10 | Concurrency results needed interpretation beyond an exception. | Explained independent writers, committed-history inspection and the SQLite evidence boundary. |
| 11 | CQRS and command/event ownership were insufficiently developed. | Added a five-step effect trace, local CQRS, and failed-command audit reasoning. |
| 12 | Schema compatibility could hide a change in meaning. | Worked different input/review versions, envelope identity, producer trust and semantic fixtures. |
| 13 | Deferred work omitted a detailed lost-response history. | Added receipts, commit uncertainty, actionable status and three recovery histories. |
| 14 | Relay recovery and retention were too compressed. | Explained claims, lease expiry, guarded completion, backfill and the distinction from event sourcing. |
| 15 | Duplicate protection needed clearer scope at each boundary. | Developed canonical input comparison, payload conflicts, business uniqueness and provider limits. |
| 16 | Convergence and mixed-age views could seem automatic. | Added snapshots versus changes, checkpoints, progress conditions and a cancellation walkthrough. |
| 17 | Compensation lacked a full transition and restart analysis. | Corrected the general saga definition, distinguished its orchestrated form, and added guarded transitions, timeout/success races and cleanup recovery. |
| 18 | Model evaluation stopped short of a complete admission decision. | Traced a wrong interpretation, critical-error classes, the adoption decision and user correction. |
| 19 | Small-model terminology and local operation needed context. | Defined parameters, quantisation and context, then traced transport, artifact provenance and retry cost. |
| 20 | Determinism could be inferred from generation settings. | Separated model variation from fixed-rule decisions, then worked stale acceptance and schema authority. |
| 21 | Retrieval mechanisms, source lifecycle and citations were underexplained. | Added embeddings and reranking, revocation propagation, prompt injection and citation-support checks. |
| 22 | Task counts could be confused with plan completion. | Developed identity levels, dependency cycles, partial outcomes and a complete agent demonstration. |
| 23 | Delegation and retained sessions needed sharper authority boundaries. | Added scoped grants, current revocation, direct server tests and distinct recovery capabilities. |
| 24 | Identity facts and caches lacked an end-to-end review. | Defined claims and principals, developed three guards and traced authorization across adapters. |
| 25 | The cryptographic mental model was too abbreviated. | Explained encoding, hashing, signing and encryption, then separated disclosure, binding and business trust. |
| 26 | One-time acceptance needed a concrete persistence explanation. | Added illustrative guarded SQL, row-count requirements, rollback, concurrent acceptance and trust configuration. |
| 27 | Evidence expiry during a provider call needed a complete history. | Added precise time semantics, late success, targeted release, renewal and the residual external race. |
| 28 | Local setup could obscure network namespaces and retained state. | Explained loopback and ports, four readiness levels, ordered diagnosis and reset semantics. |
| 29 | Cloud products appeared before enough privilege and network reasoning. | Developed control/data planes, role scopes, DNS, relay wake-up and staged Azure qualification. |
| 30 | Deployment stages lacked a sufficiently detailed compatibility example. | Added declarative limits, release manifests, an expand-and-contract walkthrough and partial-release recovery. |
| 31 | Telemetry lacked a worked diagnostic record. | Added span/metric/log roles, cardinality, a synthetic record and stage-by-stage obligation diagnosis. |
| 32 | Readiness terminology and recovery objectives were compressed. | Defined RPO/RTO and SLI/SLO, then developed external-effect restore and threat review. |
| 33 | Benchmark boundaries and costs needed more explanation. | Defined allocation and DI setup, separated comparison questions and explained percentile composition. |
| 34 | The compilation chain and AOT evidence needed fuller context. | Explained JIT, source generation, trimming and reflection, then traced a new response branch. |
| 35 | Measurements lacked enough statistical and workload context. | Developed cold-start boundaries, percentiles, open/closed-loop load and operation conservation. |
| 36 | Scaling needed more detail about work held outside queues. | Explained prefetch, in-flight limits, shared quotas, jitter, ordering and controlled saturation. |
| 37 | Evolution remained a high-level decision list. | Worked bounded experiments, fitness checks, online projection migration and single-writer ownership. |
| 38 | Extraction needed a concrete cutover and authority analysis. | Separated host/service boundaries, current-prerequisite dependency and transfer of outstanding O7. |
| 39 | Architectural transfer risked copying the original domain policy. | Developed money semantics, mandatory reservation, late outcomes and bounded AI procurement tasks. |
| 40 | The conclusion needed stronger synthesis and review guidance. | Connected the six architectural questions, added a final design review and explicit evidence boundaries. |

## Concept order and reader support

Earlier definitions now cover tenant boundaries, database acceptance, HTTP entry points, model size, search mechanisms, identity facts, recovery objectives and runtime costs. Later chapters recap concepts at the boundary where their detailed application matters.

The [reading guide](READING-GUIDE.md) explains figure views, abbreviated identities, prerequisites and the three kinds of walkthrough. The [glossary](GLOSSARY.md) supplies chapter links for recurring terms. These support the definitions in the prose rather than requiring the reader to infer a mechanism from code.

The introduction now distinguishes the existing parity checks from future runtime measurements and describes Azure work as a target qualification path. It no longer implies that a complete cloud workflow or model comparison has already run.

## Diagram corrections

The chapter figures keep their existing numbering. Corrections include the following.

- The agent tool sequence now routes permitted facts and denials through the trusted adapter.
- The identity sequence returns the public response through its authentication adapter.
- The retrieval sequence explicitly checks generated citation membership and support.
- The credential sequence includes the current-case guard in atomic challenge acceptance.
- The Azure topology labels committed outgoing work so a data-flow arrow cannot be mistaken for an implemented push mechanism.

The reading guide explains that arrow semantics depend on the declared view. A sequence illustrates one history. A logical ownership view does not establish a separate host. A rendered figure does not prove delivery or transaction guarantees.

## Walkthrough improvements

Expanded walkthroughs identify the input, trusted context, committed records, losing condition and expected user-visible result. Failure cases now trace ambiguous commits, stale suggestions, mixed-age views, compensation, revocation, evidence expiry, cloud permission failures, partial releases and restored databases with surviving provider effects.

The existing runnable listings retain their scope. New SQL and diagnostic JSON are explicitly illustrative specifications. They are not presented as a complete runnable verifier or telemetry implementation.

## Verification record

The verification results for this revision are recorded in the [roadmap](../ROADMAP.md). Checks cover proposal order, chapter headings, local links, figure numbering, code fences, sequence coverage and numbered walkthroughs. Rendering and executable lessons require separate runs. A mechanical check cannot certify that every concept is understandable or that every architectural decision is correct.

For this revision, the outline and structure check passed for all forty chapters, all seventy-eight Mermaid figures rendered to SVG, and the corrected agent, credential and Azure figures passed visual inspection. The executable manuscript lessons and both existing JIT/AOT HTTP artifacts passed. The two deliberate mutations still reproduced the intended missing-effect and stale-review failures. No live integration or performance qualification was added.

## Remaining publication gates

| Gate | Remaining evidence |
| --- | --- |
| Complete companion integration | Real PostgreSQL transaction races, relay claims, broker recovery, provider reconciliation and cancellation drills |
| AI qualification | Selected model artifacts, labelled evaluation runs, resource observations and direct server authority tests |
| Credential qualification | Exact library snapshot and protocol profile, issuer/holder verification, replay races, account mapping and expiry boundaries |
| Azure qualification | Reviewed deployable artifacts, real workload identities, network paths, managed-service faults and cleanup |
| Performance | Raw measurements from the declared harness and complete operation accounting |
| Independent review | .NET, distributed-systems, AI and identity review, plus a reader unfamiliar with the design |
| Publication layout | Web, PDF and EPUB navigation, figure size, accessible descriptions, code wrapping and copy-editing |

All chapters remain marked Draft. This revision is a substantial editorial pass. It does not certify a production system or a final publication edition.

## Release review pass

The reader-edition pass retained the proposal's exact chapter order and normalised recurring terminology and spelling. It added earlier definitions and the proposal's recurring callouts where they clarify an actual decision. The three pillars remain connected through the approval and fulfilment story.

Chapter 22 now shows the exact tasks and terms Priya reviews, their prerequisites and completion evidence. Chapter 26 adds an executable guarded-write lesson while keeping the protocol verifier and PostgreSQL race separate. Chapter 28's broker probe was corrected after an isolated startup exposed the difference between node health and broker readiness. Chapter 29 defines messaging entities before using the topology. Chapter 35 adds a measured eligibility startup exercise, raw observations and a repeatable harness.

The edition includes a reader-facing decision index, reproducible build and three formats. See the [release verification record](../ROADMAP.md) for the tested scope and outstanding release gates.

## Standalone reader copy

The opening now follows Maya’s request through approval, a delay and an uncertain allocation. This lets the reader understand the human problem before introducing ServiceMind’s architecture. Chapter 1 develops the distinct decisions in that story. Chapters 2–4 continue through a failed demonstration, the browser lab and the choice of an initial structure. Later chapter openings use concrete situations where a definition alone did not motivate the design.

The [Python Tutorial](https://docs.python.org/3/tutorial/appetite.html) starts with familiar work before introducing the language. [Pro Git](https://git-scm.com/book/en/v2/Getting-Started-About-Version-Control) grounds its first concept in the reader’s need to recover and compare files. Microsoft’s [.NET web application guide](https://learn.microsoft.com/en-us/dotnet/architecture/modern-web-apps-azure/) and its [eShopOnWeb companion](https://github.com/NimblePros/eShopOnWeb#ebook) identify the audience and give the reader a concrete application to explore. [Designing Data-Intensive Applications](https://www.oreilly.com/library/view/designing-data-intensive-applications/9781491903063/ch01.html) offers a model for organising deeper treatment around system properties and trade-offs. ServiceMind borrows the editorial technique, with the sequence and examples specific to its own workflow.

The introduction, closing chapter and appendices now address the reader directly. The build rejects links to editorial planning files. Reader formats are separate from proposal, roadmap and review material. Local testing limits appear where they help the reader run or interpret an example.

## Review of the supplied ebooks

The review used the introductions and selected design, testing and operations chapters in all three supplied PDFs. Shane Larson's *Designing Event-Driven Architecture* uses delivery semantics, failure scenarios and pattern-choice tables to support design discussions. Chapters 11 and 15 now give ServiceMind readers an equivalent way to choose a delivery path and locate the last confirmed effect before retrying. [Author's book page](https://www.grizzlypeaksoftware.com/books/designing-event-driven-architecture)

Xiao Ma and Chi Wang's *Multi-Agent AI Engineering* examines bounded autonomy, explicit handoffs and the cost of coordination. Chapters 22 and 23 now show where ServiceMind benefits from one model, where ordinary code owns the workflow and when the status assistant has to stop. [Publisher's book page](https://www.packtpub.com/en-in/product/multi-agent-ai-engineering-9781806690879)

Steve Smith's *Architect Modern Web Applications with ASP.NET Core and Azure* distinguishes architecture guidance from the observations available through its reference application and tests. Chapter 9 now follows a symptom from the running ServiceMind endpoint to the test that can explain it. [Microsoft's guide](https://learn.microsoft.com/en-us/dotnet/architecture/modern-web-apps-azure/)

## Structural pass across all forty chapters

The previous revision established a better opening and cleaner reader editions. It left repeated explanations inside later chapters and blurred several neighbouring responsibilities. This review revisited the entire proposal and edited each chapter around its primary question.

| Chapters | Editorial change |
| --- | --- |
| 1–4 | Trace the exact change Priya approves, compare operation-specific failures and distinguish the lab from the reference workflow and deployment choice. |
| 5–10 | Separate layered organisation, operation slices, policy dependencies, module write ownership, Sinew execution and database concurrency. Remove overlapping walkthroughs and put outcome checks next to the boundary that owns them. |
| 11–17 | Give message meaning, contract compatibility, the HTTP promise, outbox recovery, retry identity, projection gaps and process upgrades separate teaching objectives. |
| 18–23 | Add a worked comparison for model admission, identify repeatable runner evidence, run a permitted retrieval fixture, account for tasks by approved identity and make delegated revocation testable. |
| 24–27 | Separate actor and resource authority from credential verification. Use a distinct contractor case R84 and trace expiry before and after provider initiation. |
| 28–32 | Add local database and broker checks, a cloud permission drill, a partial-release recovery path, a targeted diagnostic alert and a restore reconciliation rule. |
| 33–36 | Tie invocation benchmarks to decisions, test AOT failure paths, explain measurement boundaries and work through a provider quota that extra workers cannot raise. |
| 37–40 | Start with an ownership correction inside the current deployment, make worker cutover authority explicit, distinguish supplier and budget outcomes, and finish with a worked capstone tied to the existing executable lessons. |

The reader editions mark each part at its first chapter. The revised proposal and editorial notes stay outside the book. No integration result has been promoted from an isolated lesson to an end-to-end claim.

## Journey revision on 14 December 2026

The current brief is the [chapter journey review](CHAPTER-JOURNEY-REVIEW.md) and [second developmental review](SECOND-DEVELOPMENTAL-REVIEW.md). The proposal, publication plan and roadmap now prioritise distinct chapter outcomes and connected implementations. The broader [ServiceMind request](SERVICEMIND-USE-CASE.md) motivates the [Sinew feature demonstrations](SINEW-FEATURE-COVERAGE.md). The pinned source identifies workflow-engine, saga-host, stream, batch and ordering limits that the application must not conceal.

Chapters 13–17 were rewritten as a continuous investigation of browser receipt recovery, producer commitment, receiving effects, delayed views and compensation. Chapters 14 and 15 now share saved messages in a disposable SQLite file. Their printed lessons and deliberate failure mutations passed. The revision also corrected the introduction and continuity in Chapters 1, 3, 6, 7, 9, 10, 11, 19, 20, 22 and 40. Full query code remains in 9, conditional approval SQL in 10 and two-runtime publishing in 34.

The remaining chapters retain their draft status. Their detailed future implementation work is listed in the roadmap. This batch does not complete the continuous .NET lifecycle, real transport, local-model evaluation, .NET verifier or Azure deployment.

## AI journey revision

Chapters 18–23 now develop one ambiguous input through task evaluation, a full runner response, validation, scoped source retrieval, a separately approved P12 and current delegated authority. Related sections were consolidated and original listings gained explained outcome traces. Chapter 22 adds a bounded recorded tool loop to the task-accounting exercise. Chapter 23 adds a runnable C# grant table. The standalone lesson boundaries remain explicit.

The companion Archify overview illustrates the reference design. It is accompanied by editable source and an artifact receipt. The [diagram policy](../publishing/DIAGRAMS.md) distinguishes interactive review, static print legibility and detailed Mermaid views.
