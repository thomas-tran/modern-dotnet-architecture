# Findings register, December 2026 review

> This review uses the forty-chapter numbering that preceded the December 2026 restructure to thirty-eight chapters. Its links point to the renamed chapter files.

Every finding from the six review passes, grouped by batch. Sev is severity and Conf is confidence. Rows marked **Checked** were confirmed against the files after review. The synthesis and recommendations are in [the main review](EDITORIAL-AND-ARCHITECTURE-REVIEW.md). Line numbers refer to the working tree on 19 December 2026, including uncommitted edits.

This is an editorial planning document. It is not part of the reader edition.

## Introduction, Reading Guide, Glossary and Chapters 1–8

Scores: readability 5 · depth 4 · soundness 7.

| File:line | Category | Sev | Conf | Issue | Fix |
|---|---|---|---|---|---|
| INTRODUCTION.md:37 | Market / reader | High | High | Talks down to the stated audience: ".NET is the software platform used for the examples". | Cut it. Move platform basics to an "If you're new to .NET" appendix. |
| INTRODUCTION.md | Market | Med | High | No "what you'll build", no part map, no learning outcomes. The stack (Sinew, PostgreSQL, RabbitMQ, Service Bus) is never named, and Sinew is not mentioned at all. | Add a stack box, an 8-row part map and 5 learning outcomes. |
| INTRODUCTION.md:37, 41, 43 | Reader | Low | High | The "no setup needed" reassurance appears twice. The companion-exercises link points to `EDITION-NOTES.md`. | Merge the two reassurances. Use a link name a reader would recognise. |
| READING-GUIDE.md:31–53 | Cognitive load | Med | Med | A 15-identifier table, including three version counters, arrives before the reader cares about any of them. There is no cast list. | Replace it with a "Maya's case at a glance" timeline and a "Who's who" table. |
| READING-GUIDE.md:57, 61 | Readability | Low | Med | Hard to parse: "Short identities are reused to make that changed condition easy to compare". | Rewrite with a worked branch-point example. |
| READING-GUIDE.md:12–17; ch04:97; ch08:86–92 | Figures | Med | Med | The dashed `-->>` arrow is used both for replies and for async messages. The arrow convention is never stated. | `->>` for a call, `-->>` for a reply, `-)` for an async message. State the rule in the guide. |
| READING-GUIDE.md:7–15 | Architecture / market | Low | High | The view taxonomy mirrors C4 and 4+1 without naming them. C4 is absent from the whole book. | Map Figure 1.1, 4.1, 4.3 and 8.1 to C4 levels. Cite Simon Brown. |
| GLOSSARY.md:37; ch06:50 | Technical | Med | High | CQRS is defined as CQS (Meyer). The entry is filed under Messaging but links to Ch 6. | Define CQS and CQRS separately. Say which one ServiceMind uses. |
| GLOSSARY.md | Reader | Med | High | Missing terms used heavily in Ch 1–8: policy, port, adapter, composition root, DI, use case, case, terms, eligibility, fulfilment, provider, durable, commit, broker, handler, dispatcher, Sinew, DTO, repository, ADR, event sourcing, worker, host. | Add the entries and tighten the vacuous ones. |
| ch01:23; ch03:25; ch07:11 | Readability / accuracy | High | High | Three different definitions of **policy**. | Use one. Call the Sinew one "access policy" everywhere. |
| ch02:11, 13, 110; ch03:11–17; ch04:25; ch06:58; ch07:17, 159 | Repetition | Med | High | Terms are re-defined across chapters: process, endpoint, HTTP, runtime, case, adapter, optimistic concurrency, query and command. | Define each term once and link to the glossary afterwards. |
| ch01–ch04 | Pacing / market | High | High | About 8.5k words with no C# before Ch 5. | Add a 15-line C# taste in Ch 1 (`Case`, `Terms(Revision)`, `Decision`). Compress Ch 2. |
| ch01:19; ch07:75 | Architecture realism | Med | Med | Inventory is called a tenant, but Maya joins the Inventory *team*, so team and tenant blur. | Make tenants customer organisations, or use "organisational scope". Defer tenancy to Ch 24. |
| ch01:36, 51; ch02:98; ch03:23, 66 | Readability | Med | High | "Assistant" means both the ticket interpreter and Priya's agent. | Use two names, "interpreter (Analysis)" and "Priya's agent". |
| INTRO:7; ch01:3; ch02:3; ch04:3; ch05:3 | Story | Med | High | Alex is a service-desk user in the Intro and Ch 1, then later chooses the architecture and reads controllers. | Say in the Intro that Alex is the platform engineer who builds ServiceMind. |
| INTRO:19; ch01:105–119; ch02:48–78; ch04:74–102; ch06:160; ch08:116–122 | Repetition | Med | High | The "what survives an interruption" outbox preview appears six times before Part III. | Keep it in Ch 1 and Ch 4. Reduce the others to cross-references. |
| ch02:5 vs 96 | Consistency | Low | Med | Sarah asks about another *tenant*, then "Sarah's question about team membership". | Align the two. |
| ch02:56–72 | Figures | Low | Med | Fig 2.1 shows the failure as a self-call, with no email provider. The caption uses "outbox" before the term is defined. | Add an Email participant. Define or drop "outbox" in the caption. |
| ch02:92–100; ch05:91–104 | Technical / market | Low | High | BOLA/IDOR and mass assignment are described but never named. | Name both with OWASP API Top 10 references. |
| ch02:116 | Attribution | Low | Med | The SEI quality-attribute scenario is used without citation. | Cite Bass, Clements and Kazman. |
| ch03:1–5 | Opening | Med | High | Opens with an instruction before the reader knows how to start the lab. The actor order differs from the steps. | Open with the question being tested. Align the actor order. |
| ch03:9–33 | Pacing | High | High | About 25 lines of definitions (SDK, runtime, project, package, ASP.NET Core, process, browser, HTTP, endpoint, API, terminal) before the first command. | Compress to a 5-line Prerequisites box. |
| ch03 title | Structure | Med | High | "Introducing ServiceMind" runs one stateless endpoint. There is no repo map, module view or target architecture. | Add a repo map and an end-state container figure. |
| ch03:13, 21 | Market / architecture | High | High | Sinew is introduced with no comparison to MediatR, Wolverine, Mediator or plain handlers, and no provenance statement. | Add a "Why Sinew, and what you'd use instead" sidebar. |
| ch03:33, 60, 130 | Reader | Med | High | AOT verification details leak into the introduction. | Move them to Ch 34 or the companion README. |
| ch03:62; ch06:117–123; Requests Program.cs:6 | Code | Med | High | The fallback port 5081 is the Requests host's default, so the two hosts can collide. Ch 6 never states the port. | Use 5090. State the URL in Ch 6. |
| ch03:66–68; ch06:34 | Domain realism | Med | Med | Maya is refused when checking eligibility of her own request. | Let requesters check their own terms. Show denial with the agent or a cross-tenant caller. |
| ch03:128 | Consistency | Low | High | "ineligible result" does not match the verdict label `outside-policy`. | Use `outside-policy`. |
| ch03:76, 98–111 | Technical / market | Low | Med | Custom `{status, reason}` error bodies with no mention of ProblemDetails (RFC 9457). The labs are PowerShell only. | Adopt or justify ProblemDetails. Ship a `.http` file and curl equivalents. |
| ch04:31–45, 125–135 | Architecture | Med | Med | The ADR has no Status or Date. Conway's law and the distributed-monolith risk are missing. Tests do not enforce boundaries. | Add Nygard ADR fields, architecture tests and a Conway paragraph. |
| ch04:106–119; ch06:129; ch10:204 | Consistency | Med | High | Fig 4.3 says PostgreSQL, but the first persistent lab uses SQLite, which is not defined until Ch 10. | State in Ch 4 that early lessons use SQLite. Define it in Ch 6. |
| ch04:104–123 | Market | Med | Med | Local PostgreSQL and RabbitMQ orchestration without mentioning .NET Aspire. | Justify Compose or offer an AppHost. |
| ch04:80–100 | Figures | Med | Med | Fig 4.2 says the worker can be stopped during the commit, but the worker is not part of it. `W->>D` has Fulfilment reading Requests' store, contradicting Ch 8. | Add a Relay participant and reword the note. |
| ch04:151 | Ending | Med | High | Ends on a forward reference to Ch 38, with no Previous/Next nav and no problem handed to Ch 5. | Close with the review-queue problem and add the nav. |
| ch04:1–49 | Cognitive load | Med | High | About 20 new terms in one chapter. | Move "Define the units" to the glossary. |
| ch04 title | Structure | Low | Med | Nothing .NET-specific: no solution layout, `.slnx`, `Directory.Packages.props` or project per module. | Show the initial solution tree. |
| ch05:15–44 vs ch07:27–40 | Structure / accuracy | High | High | **Checked.** The "traditional" layered tree already has `Ports/IApprovalStore.cs`. That is Onion or Clean, so Ch 7's inversion is not new. | Show a true N-layer design in Ch 5. Let Ch 7 invert it. |
| ch05:46–71 vs ch07:134–155 | Overlap | Med | Med | Fig 5.2 already traces the conditional approval write. | Keep only the display-change trace in Ch 5. |
| ch05 | Teaching | Med | Med | The classic layered pains are missing: fat services, shotgun surgery, anaemic model. There is no files-touched comparison. | Add a table of files touched: layered against slice. |
| ch02:38; ch05:121 | Repetition | Low | High | The seven-to-five-day limit change appears twice. | Use it in one chapter only. |
| ch06 | Code | High | High | A VSA chapter with no slice code and no folder tree. | Print `Features/SubmitRequest.cs`, its endpoint mapping and the tree. |
| ch06:142–156; RequestStore.cs; Program.cs | Architecture / code | High | High | Slices are 13-line pass-throughs to a shared `RequestStore`, the "large shared service" that Ch 5:142 warns against. The Ch 7 pure policy is not used. | Restructure per slice (REPR), or justify the store as the module's persistence boundary. |
| ch06:65 vs 125; INTRO:5 | Story | Low | High | Three different ticket texts. | Use one canonical text. |
| ch06:65, 131 | Architecture | Med | Med | A client-chosen "R42" acts as the identity in a tenant-wide namespace. | Label it as a lab shortcut. Show a server-generated ID plus an `Idempotency-Key`. |
| ch06:73, 129 | Readability | Low | Med | `"revision":0`: it is unclear which counter this is. | Rename the field `reviewRevision`. |
| ch06:78 | Readability | Low | Med | `database.dev` is unexplained. | Gloss it once. |
| ch01:131; ch05:11; ch06:172 | Readability | Med | High | "Repository" means both the pattern and a Git repository. | Use "code repository" for Git. |
| ch06:15–32 | Figures | Med | High | The shared catalogue rule is drawn inside the Query slice. | Place it outside both slices. |
| ch06 | Teaching | Med | Med | No VSA trade-offs: duplication, extraction, cross-cutting pipeline, REPR, `MapGroup`. No attribution to Bogard. | Add a short "Costs of slices" section. |
| ch06:156; ch04:43 | Structure | Med | Med | The labs run two hosts although Ch 4 commits to one deployment unit. | Explain the scaffolding hosts in one sentence. |
| ch07:7–21 | Technical | Med | High | Port and adapter are Hexagonal terms (Cockburn), presented as Clean Architecture. | Add a Hexagonal → Onion → Clean lineage paragraph. |
| ch07:80–86 | Code consistency | High | High | **Checked.** The lesson maps self-approval to `Hidden`. The companion returns `403 self-approval` (`RequestStore.cs:116`). "Decision already made" maps to `Refresh`. | Add a `Forbidden` verdict and align the lesson with the code. |
| ch07:122 | Code | Low | High | Walk step 4 has no row in the table. | Add the row. |
| ch07:176 | Reader | High | High | **Checked.** "after inserting D4": D4 is never introduced in Ch 1–7. | Say "a decision record", or introduce D4 at Fig 7.2. |
| ch07:157–163 | Readability | Med | High | Dense: "accept only the expected pending revision under the required current local assignment". | Split into plain sentences with an example. |
| ch07:21; book-wide | Market / technical | High | Med | Raw SQL only. EF Core appears once. No concurrency tokens, `ExecuteUpdateAsync` or Dapper. | Add "why raw SQL here, and the EF Core equivalent". |
| ch08 | Code / architecture | High | High | "Designing a modular monolith" has no code: no project layout, `internal`, module registration, architecture test or schema grants. | Add the solution tree, `AddRequestsModule()`, one architecture test and a schema-plus-role snippet. |
| ch08:23, 70 | Technical | Med | Med | Undersells compile-time and database-role enforcement. | State which mechanism enforces which boundary. |
| ch08 | Teaching | Med | High | No bounded context, shared kernel or context map. | Add one paragraph relating modules to bounded contexts. |
| ch08:3–5 | Story | Med | Med | The opening assumes Maya's cancellation with no branch-point marker. | Open with "In one run, Maya cancels after O7 starts…". |
| ch08:15, 132 | Reader | Med | Med | Undefined forward references: "evidence receipts", "projection positions", "raw training presentations". | Cut or gloss each one. |
| ch08:148; ch09:3, 11 | Structure | High | High | The hand-off is a non sequitur, and Ch 9 returns to the stateless query. | Reorder (see the structural proposals). |
| ch04:51–64 vs ch08:25–64 | Figures | Low | Med | Fig 4.1 lacks the outcome arrow. Fig 8.2 shows 3 of 5 modules. | Align the module views. |
| ch01–08 | Prose style | Med | Med | Staccato sentences and abstract nouns ("owner" 57×, "boundary" 36×). | Add connectives. Use actors and records as subjects. |
| ch01–08 | Market | Low | Med | No reusable takeaway at chapter end. | Add a 3-line "Decision you can reuse" box. |
| ch01:71 | Readability | Low | Med | "control history" is jargon. | Say "the baseline run". |
| ch03, ch06 | .NET 10 currency | Med | Med | The Requests host hand-validates in Program.cs. | Use minimal-API `AddValidation()`, `TypedResults` and ProblemDetails. |

### Structural proposals

1. Merge Ch 2 into Ch 1, or cut it to about 1,200 words. Readers should reach running code by about page 25.
2. Make Ch 3 a real tour: repo map, end-state container view, stack. Move SDK and HTTP basics to an appendix.
3. Give Ch 5 a true "before" and drop Fig 5.2.
4. Make Ch 6 the design chapter and Ch 9 the first build (SubmitRequest and ConfirmTerms through Sinew).
5. Add "Enforce the boundary" to Ch 8.
6. Add three positioning sidebars: why Sinew; raw SQL or EF Core; naming the patterns.
7. Replace the Reading Guide's identifier table with a timeline and a cast list.

## Chapters 9–16

Scores: readability 5 · depth 6 · soundness 8. Every printed listing checked matches the companion line for line: `ApprovalRaceLesson`, `ContractLesson`, `ConsumerLesson`, the `ProducerLesson` excerpts, `CheckEligibility` and OutboxShop at Sinew 1.0.0.

| File:line | Category | Sev | Conf | Issue | Fix |
|---|---|---|---|---|---|
| 12:230–232 | Structure | High | High | **Checked.** Two uncommitted paragraphs on monitoring events, PagerDuty and discovery follow the hand-off to Ch 13. | Delete them, or move them to guides 11 and 12. |
| 15:287 | Structure | High | High | The same defect: an uncommitted discovery-inbox paragraph follows the hand-off. | Delete it, or make it a one-line lab pointer. |
| 14:186, 15:7 (book-wide) | Technical | High | High | At-least-once delivery is never named, and the exactly-once myth is never addressed. | Name it in Ch 14. Add a box: exactly-once is a property of the local effect, not of the transport. |
| 14:180 | Technical | High | High | "Confirmed the send under its configured contract" omits publisher confirms, persistent mode, quorum queues and the mandatory flag. RabbitMQ confirms an unroutable message and then drops it, which is the "missing subscription" case in 16:113. | Spell out the RabbitMQ and Service Bus send guarantees. Link to 16:113. |
| 15:7, 15:190 | Technical | High | High | No poison-message, retry or DLQ path. Sinew retries a thrown `InvalidDataException` up to `MaxDeliveryAttempts`. A requeue with no delivery limit loops forever. | Add a section on transient and permanent failure, `QuarantineRejected`, delivery limits and the DLQ. Replay from the DLQ must fit inside inbox retention. |
| 14:126–133 | Technical / code | High | High | `PublishAsync` stages in the current transaction or "a short transaction of its own". Dropping `transactions.Use(...)` silently recreates the early-commit bug. | Warn about it explicitly. Add a rollback test. Prefer `MessageStager.StageAsync(joined, …)`. |
| 14:152–186 | Technical | Med | High | The relay is described only abstractly: no polling vs CDC and no claim SQL. Sinew's docs say "Polling only. There is no CDC mode." | One paragraph on polling, CDC and LISTEN/NOTIFY. Print the `FOR UPDATE SKIP LOCKED` claim. |
| 14:182–184, 16:36–54 | Technical | Med | High | Ordering is never tied to the relay. Sinew orders per shard and key, and its staging transactions commit one at a time. | State the ordering-key decision and the serialisation cost. |
| Book-wide (focus 9, 14) | Architecture | High | High | No .NET alternative named: MassTransit, NServiceBus, Wolverine, Brighter, CAP, an EF Core interceptor, Dapr or MediatR. 2PC is not named as the rejected option. | Add one decision table in Ch 14 and one line in Ch 9. |
| 13:7, 14:150, 14:190, 16:79 | Repo consistency | Med-High | High | The chapters say "target design", but `BrokerMessaging.cs` runs the real stack and LOCAL-PRODUCTION-VERIFICATION.md:18 verifies approval during a RabbitMQ outage. | Add a "Run it on the real stack" step. Excerpt `BrokerMessaging.cs`. |
| BrokerMessaging.cs:110–115 vs 11:91, REFERENCE-ARCHITECTURE | Repo consistency | Med | Med | **Checked.** One contract per recipient, so the producer knows its subscribers. The book teaches one fact fanned out to independent subscriptions. | Explain the trade-off, or switch the demo to topic fan-out. |
| 12:17–33 | Technical / repo | Med-High | High | The example envelope is bespoke. Sinew's default envelope is CloudEvents 1.0. | Print the real CloudEvents JSON for E9. Mention AsyncAPI. |
| 12:190–196 | Architecture | Med | Med | Consumer-driven contract testing is described but not named. | Compare repository fixtures, a schema registry and Pact. |
| 12:61–71, 97–99 | Technical | Med | High | Additive and breaking changes are not distinguished. Sinew rejects an unregistered v2. Upcasting is not built into Sinew. | Add a rule box: dual registration, dual publish or an upcaster, plus a drain plan. |
| 12:93–107 vs 12:136 | Code | Low | High | `Read` classifies only `revision`. Other failures throw unclassified exceptions. | Wrap property access in one `InvalidDataException`, or narrow the claim. |
| 10:263, 12:24, 30, 176; RequestStore.cs:159 | Story | Low | High | Tenant appears as "Inventory", "inventory" and "demo". `decidedAt` is a Monday but the text says Friday. The code uses `CancelFulfilment`, the book `CancelOperation`. | Use one tenant, one time and one message name. |
| 11:7, 11:31 | Architecture | Med | High | Why send both M9 and E9? Choreography is rejected only implicitly. | Add an explicit decision and say when choreography wins. |
| 11:102 | Code | Med | High | No code. Sinew has no remote `SendAsync`, so M9 is an integration event staged to a queue. | Add a ~10-line listing and one reconciling sentence. |
| 11:120; GLOSSARY.md:37 | Technical | Med | High | CQRS defined as CQS. | Name CQS in Ch 11. Reserve CQRS for Ch 16. |
| 11:54–70 | Figure | Low | High | Fig 11.2 has no relay or broker. `ResourceProvisioned` lacks Ref7. | Add a relay and broker lifeline. |
| 11:104–110, 12:168–170, 216–220 | Repetition | Low-Med | High | "An event is not a grant" is taught three times. Event notification and event-carried state transfer are never named. | Keep one treatment in Ch 12 and name both styles. |
| 13:1 | Structure | Med | High | The title promises asynchronous messaging, but the chapter has no broker. | Retitle it, or add broker fundamentals. |
| 13:50 | Code | Med | High | `POST /requests/R42/approve` against the real `/{id}/approval` route. | Use `/approval`. |
| 13:52, 113; 14:89 | Technical | Med | High | The key `approve-r42` is derived from the resource. Status codes for key misuse are unstated. | Use a client GUID. Cite the IETF draft (422 and 409). |
| 13:110–117 vs 14:51 | Consistency | Low | High | The receipt is checked before the transaction in Ch 13 and inside it in Ch 14. | Align the two, or explain why both are safe. |
| 13:71–77 | Consistency | Low | Med | Status names that do not appear in Fig 10.3 or R.3. | Add a case-state to public-status mapping. |
| 10:140–146 | Architecture | Med-High | High | EF Core concurrency tokens (`xmin`) and ETag/If-Match with 412 are omitted. The strongest argument for a domain revision is never made. | Add the comparison. |
| 10:177–185 | SQL | Med | High | The UPDATE never bumps the case-state version that Ch 16 relies on. `RETURNING` echoes `@expected`. | `SET …, state_version = state_version + 1 RETURNING state_version`. |
| 10:321–329 | Technical | Med | High | The reviewer-grant lock has no SQL. Write skew is not named. | Print `FOR SHARE` against the revocation UPDATE. Note SERIALIZABLE as the alternative. |
| 10:341–353 | Figure | Med | High | Fig 10.3 omits two transitions that Fig R.3 has. | Add them or caption the figure as a subset. |
| 10:156–158 | Figure | Low | High | `D-->>P … through API` skips the API participant. | Route through A. |
| 10:381–399 | Figure | Low | Med | Fig 10.4 is effectively a table. | Use a table or a timeline. |
| 10:45–73, 212 | Lab | Med | High | Relies on `$base` and `$maya` from Ch 6. The 409 prints as a red error. No expected JSON is shown. | Re-declare the variables, use `-SkipHttpErrorCheck`, print the expected bodies. |
| 10:29–33, 331–337, 405–411, 373 | Pacing | Med | High | The retry receipt is explained twice here and again in Ch 13. The privacy section is off-topic. | Move material out; target about 3,500 words. |
| 10:83 | Reader | Low | Med | Explains Mermaid source tokens that print readers never see. | Describe the rendered glyphs. |
| 9:9–17, 3:19–23, 6:144 | Repetition / structure | Med | High | Redefines terms from Ch 3. Not actually the first Sinew feature. | Recap only and retitle, or rebase on Requests. |
| 9:25–46 | Architecture | Med-High | High | No simpler alternative is weighed: `RequireAuthorization`, MediatR, Mediator or Wolverine. | Add a decision paragraph. |
| 9:200–210 | Verification | Med | High | No command, expected output or test. | Print three calls with their codes. |
| 9:3–5, 206 | Domain | Low-Med | Med | Only the reviewer may ask about eligibility. | Let the requester run the query. |
| 9:93–101 | Code | Low | High | Mixes `TypedResults` and `Results`. The 500 branch has no ProblemDetails body. | Use one style and `Results.Problem`. |
| Ch 9 | Pacing | Low-Med | High | 15 H2s in 240 lines. | Merge into about six sections. |
| 15:46–162 | Listing | Med | High | Prints all 115 lines including the harness. | Print `Receive` and make `Run` a scenario table. |
| 15:181–194 | Technical | Med | Med | Concurrent in-flight duplicates are not covered. | `INSERT … ON CONFLICT DO NOTHING` plus a row-count check. |
| 15:138, 219; Ch 14–15 | Reader | Med | High | Identifier overload: M10 and M11 appear unexplained, and "Retrying M9 retains M9" reads as a puzzle. | Pair a name with each ID. Add a legend per chapter. |
| 15:36–38 | Architecture | Low-Med | Med | The inbox-free alternative (a naturally idempotent upsert) is not discussed. | Add the trade-off. |
| 15:267–273, 14:200 | Technical | Low-Med | High | Retention advice is abstract. Sinew's retention is off by default. | Name `RetentionOptions` and give a sizing rule. |
| 15:42–44 | Architecture | Low | Med | Consumer tables live in the producer's SQLite file. | Say that one file stands in for three databases. |
| Ch 15 | Technical | Low-Med | Med | Nothing on peek-lock expiry or on duplicate detection covering only sends. | Add a sidebar. |
| 16:56–65 | SQL | Med | High | The first-row insert path is unsolved. | Print the `ON CONFLICT … WHERE source_version <` upsert. |
| 16:24 vs 16:56 | Architecture | Low-Med | Med | The page reads from Requests, but Timeline owns `case_status`. | Name the reader of the projection. |
| 16:36–54 | Technical | Med | Med | Broker ordering tools are not mentioned. | Add a short decision. |
| 16:77–113 | Verification | Med | High | Every case is on paper. | Add a projection lesson: deliver v6 then v5 and expect Cancelled. |
| 16:1, 32 | Terminology | Low | High | "Distributed workflows" belongs to Ch 17. "Read-your-own-write" is non-standard. | Retitle and use "read-your-writes". |
| 14:156–176 | Figure | Low-Med | High | One Relay lifeline for both the crashed relay and its successor. E9 is never relayed. | Add a Relay B participant. |

### Structural proposals

1. Merge Ch 11 and Ch 12 into "Messages and their contracts".
2. Turn Ch 13 into the broker chapter: "Handing off work: the HTTP promise and delivery guarantees".
3. Make Ch 14 and 15 executable on the real stack. Add the ecosystem decision record and the failure-policy section.
4. Retitle Ch 16 "Eventual consistency, ordering and projections".
5. Rebase Ch 9 on the Requests module and trim Ch 10 to about 3,500 words.
6. Give every chapter a "Run, Expect, Break" block.

## Chapters 17–24

Scores: readability 5 · depth 4 · soundness 8.

| File:line | Category | Sev | Conf | Issue | Fix |
|---|---|---|---|---|---|
| ch17:27, 40–46 | Sagas / currency | High | High | "Before choosing a saga library, write the transitions." No library or engine is named. | Add a decision table: guarded record + outbox, Sinew saga, MassTransit and NServiceBus state machines, Durable Task, Dapr Workflow, Temporal, Agent Framework workflows. |
| ch17:42–46 | Decision | Med | High | Orchestration and choreography get one sentence each. | Trace K7 under both styles and name their failure modes. |
| ch17:44 | Sagas | Med | High | No saga spans several local transactions. | Retitle the chapter, or move the P12 coordinator here. |
| ch17:7, 29–36 | Compensation | Med | Med | No pivot, compensable or retriable classification. Nothing says a compensation must be retried until it succeeds or escalated. | Add a short subsection on these. |
| ch17:79, 166 | Stale vs companion | High | High | "until the durable simulator and process adapter exist", but Demo already has `ProviderSimulator.cs` and `WorkflowWorker.cs`. | Print `RecordProviderOutcome` and `EnqueueDueRelease`. Use the lost-reply run as the deliberate failure. |
| Demo/Data/WorkflowStore.cs:173–178 | Code correctness | Low | Med | The outcome UPDATE filters only by operation. It is safe today only because of the advisory lock. | Add a state guard and check the row count. |
| ch17:48–59 | Figure | Low | High | Fig 17.1 has no terminal state, no Ready path and no refusal. | Add `Released --> [*]` and `Allocated --> Ready`. |
| ch17:138–146 | Sagas | Low | Med | Deadlines with no mechanism. | Show a due-time column or a scheduled message and the race guard. |
| ch17:156–172 | Structure | Low | High | Sections nested under the wrong H2. | Promote them. |
| ch17:174, ch18:136, ch23:186, ch24:139 | Structure | Med | High | Content continues after the hand-off. | End at the hand-off. Use one lab box. |
| ch17:168–176; ch18:130–142; ch21:167–169; ch23:170, 188–192; ch24:95–97, 121, 141–155 | Reader | High | High | Lab digressions bring in VPN, CMDB, Payroll, survival models and about 12 new roles. | Two-sentence lab pointer with no role names. |
| ch17:17–25 | Identifiers | Low | Med | Seven IDs in a table before the problem is felt. Ref8 is added later. | Introduce IDs at first use. |
| ch17:150; ch22:194; ch24:89 | Prose | Med | Med | "Scheduling must share the relevant business transaction when both belong to one promise." | Rewrite with concrete records and actors. |
| ch18 | Structure / AI | Med | High | The title promises "where AI belongs", but the content is mostly evaluation method. | Open with a table of task, consequence and reversibility against the level of assistance. |
| ch18:37–128 | Eval currency | Med | High | No Microsoft.Extensions.AI.Evaluation, no repeated sampling, no confidence intervals, no LLM-as-judge caveats. | Add a ~15-line evaluation harness. State the CI width for 20 tickets. |
| ch18:132–134 | Reader | Med | High | "right-censored observations" and "Brier score of 0.0002" are unexplained. | Move them to the lab or define them. |
| ch18:140; ch24:97 | Style | Low | High | "CI state" is ambiguous. US spellings appear in a British-spelled book. | Expand the acronym and normalise spelling. |
| Book-wide | AI currency | High | High | No IChatClient, Agent Framework, Semantic Kernel, MCP, Foundry Local, ONNX GenAI, OTel GenAI or OWASP LLM. | IChatClient in 19, `GetResponseAsync<T>` in 20, VectorData in 21, AIFunction and MCP in 22, OBO in 23. |
| ch19:56–89 | Code / currency | High | High | Only a PowerShell REST call. The hardened C# adapter `IntakeAnalysis.cs` is never cited. | Print that excerpt or an IChatClient version. |
| ch19:69 | AI correctness | Med | High | `enum = @('database.dev')` forces every answer to claim a database. | Allow none, or add an outcome discriminator. |
| ch19:86 | Code | Med | Med | `done` does not catch truncation. | Check `done_reason -eq 'stop'` and set `num_predict`. |
| ch19:26 vs 76–82 | Consistency | Med | High | The table says to record generation settings, but the listing sets none. | Add temperature, seed and `think=$false`. |
| ch19:5–28 | SLM currency | Med | High | No model families, formats, sizing or other runners. | Add a sizing and comparison table. |
| ch19:52 | Security | Low | Med | No warning that Ollama has no authentication. | One sentence. |
| Demo/Features/IntakeAnalysis.cs:56–58 | AI design | Med | High | The model result is used only if it equals the regex result, so the model never adds the interpretation the book claims. | Call it a "second opinion" pattern, or let the model fill gaps behind confirmation. |
| ch19:34–46 | Figure | Low | Med | Fig 19.1 adds little. | Merge it into Fig 19.2. |
| ch20:41–68, 95 | .NET 10 | Med | High | Duplicate detection is hand-rolled, although .NET 10 has `AllowDuplicateProperties` and `JsonSerializerOptions.Strict`. | Use `Strict` and `JsonSchemaExporter`. |
| ch20 | AI currency | Med | High | No provider-native structured output. Doesn't say that temperature 0 is still not deterministic. | Add what constrained decoding does and does not guarantee. Name OWASP LLM05. |
| ch20:97 | Accuracy | Low | High | Claims checks that the code does not make. | Reword. |
| ch20:113–129 | Figure | Low | Med | Fig 20.2 accepts an unconfirmed candidate. "Input version 2" collides with review revision 2. | Relabel. |
| ch20:145 | AI design | Low | Med | The repair loop is undiscussed. | Two sentences, with a cap. |
| ch21:36–81 | RAG depth | High | High | The RAG chapter has no retrieval or generation code. | Add PostgreSQL full-text search plus pgvector through VectorData, with the ACL inside the query. |
| ch21:13, 99 | RAG currency | Med | High | No chunking, hybrid search, recall@k, security trimming or OWASP LLM08. | Add a retrieval-choices table and metrics. |
| ch21:117–143 | RAG | Med | High | Citation support is never made measurable. | Describe the options and their limits. |
| ch21 vs Demo/Knowledge | Missed strength | Med | High | The companion copilot is extractive and avoids the citation-support problem. | Present "select, don't generate" as the simpler alternative. |
| ch21:43–56 | Terminology | Med | Med | `Tenant` in code means a team in the prose. | Rename to Team, or explain. |
| ch21:101 | AI security | High | High | Prompt injection gets one sentence. No OWASP mapping. | Add a one-page Part IV threat model. |
| ch21:107; ch23:3; ch24:3 | Reader | Low | High | Sarah returns after about 17 chapters with no reintroduction. | "Sarah, the security architect,…" |
| ch22 title, :7, :116–132 | Agent design | High | High | The "agent" is a two-step loop with one read-only tool. No event triggers the AI. | State workflow against agent. Retitle, or add an event-triggered assistant. |
| ch22:61–145 | AI currency | High | High | No real tool-calling path. | Expose `readPlanStatus` as an AIFunction or MCP tool over the Sinew query. |
| ch22:81 | Identifiers | Med | High | `("P12", 2)`: the plan revision collides with R42 revision 2. | Explain it, or use revision 1. |
| ch22:71, 116–132 | Code | Low | Med | String-typed tools and states. | Mention typed tool schemas. |
| ch22:192–200 | Reader | Med | High | Four Sinew features in four terse paragraphs with no code. | Show the `[Access]` contrast and the manifest diff. |
| ch22:198 | .NET | Low | Med | Hand-written SSE although .NET 10 has `TypedResults.ServerSentEvents`. | Use or mention it. |
| ch22:204–208 vs ch23:7, 35; ch24:3; DemoStore.cs:233–240 | Governance coherence | High | High | Maya chats with the assistant, but "Priya lets the assistant check progress". The code takes grants from the owner. | Choose one principal and align the prose and code. |
| Demo/Data/DemoStore.cs:127–130 | Security | High | Med | **Checked.** In production the agent has no `ActingFor`, and the acting-for check runs only for fixtures. This is a confused deputy. | Bind the user through OBO or token exchange. Enforce in every profile. Add a negative test. |
| Demo/Production/ProductionProfile.cs:150–155 | Security | High | Med | **Checked.** Delegated tokens with the scope become `User`. `azp` and `appid` are never checked. | Allowlist the browser client. Map other clients to Agent. |
| ch23:7–23, 168 | Identity currency | High | High | No RFC 8693 `act`, Entra OBO, Entra Agent ID, MCP authorization, RAR or CIBA. | Map the local grant fields to token claims. |
| ch23 | Human in the loop | Med | High | Nothing binds an approval to the exact arguments. No expiry, step-up or fatigue handling. | Add a digest-bound approval flow. |
| ch23:133 | Security design | Med | Med | Routes without `Access` are fail-open. | Recommend default-deny through the manifest check. |
| ch23:131; ch18:107 | Observability | Med | High | No OTel GenAI spans. The budget counts steps only. | `.UseOpenTelemetry()`. Budget tokens and time. |
| ch23:81–93 | Figure | Low | Med | No deny edge for an unknown identity. | Add one. |
| ch24:30–54 | ASP.NET Core depth | High | High | Only a docs link: no policies, resource handlers, FallbackPolicy or claims transformation. | Add a resource handler, a default-deny fallback and `dotnet user-jwts`. |
| ch24:101 | Stale vs companion | Med | High | Says it "does not authenticate production identities", but `ProductionProfile.cs` validates Entra tokens. | Print an excerpt. |
| ch24 | AuthZ currency | Med | High | No ABAC or ReBAC vocabulary, and no OpenFGA, SpiceDB, OPA or Cedar. | Add a decision row. |
| ch24:43–52 | Multi-tenancy | Med | Med | No defence in depth for the tenant predicate. | Mention RLS or EF Core global query filters. |
| ch24:15 | Entra | Low | Med | Issuer plus subject advice is generic. | Use `tid` and `oid`, and handle group overage. |
| ch24:34–38 | Code | Low | High | `/approve` against `/approval`. | Use `/approval`. |
| ch24 | PLAN compliance | Med | High | No runnable verification. | Add a forged-role and cross-tenant negative test. |
| ch21:105–111; ch23:141–145; ch24:89, 119; ch23:23 vs ch24:7 | Repetition | Med | High | Freshness and revocation are argued four times. Authentication and authorisation are defined twice. | Give each one home. |
| Part IV → ch29:22 | AI currency | Med | Med | No cloud model path. | Show the IChatClient swap. Name Foundry with managed identity. |

### Structural proposals

1. Split Ch 24 and teach general identity before agent governance.
2. Make Ch 17 a real saga chapter (move the P12 coordinator and add the engine table), or retitle it.
3. Merge Ch 19 and 20. Use the freed chapter for "Exposing application capabilities as tools".
4. Separate the workflow from the agent in Ch 22.
5. Remove lab digressions from chapter bodies.
6. Add a one-page OWASP LLM Top 10 threat model to Part IV.
7. Print companion excerpts where Ch 17, 19, 22, 23 and 24 now say "design walkthrough".

## Chapters 25–32

Scores: readability 5 · depth 5 · soundness 8. The SD-JWT mechanics are correct: the digest is taken over the ASCII base64url disclosure, as RFC 9901 requires.

| File:line | Category | Sev | Conf | Issue | Fix |
|---|---|---|---|---|---|
| ch25:9–11, ch26 | SD-JWT currency | High | High | No SD-JWT VC, OpenID4VP or VCI, EUDI or eIDAS 2.0. | Add about 400 words: `vct`, `typ: dc+sd-jwt`, DCQL, `client_id` as the KB-JWT `aud`. Say plainly that the lesson uses a bare RFC 9901 SD-JWT. |
| ch25:13–29 | Decision / proportion | High | High | No simpler alternative is weighed: a completion-only JWT or an issuer API call. The unlinkability argument (the issuer does not learn where the holder presents) is missing. | Compare the three options and say when SD-JWT wins. |
| ch25:49–58; ch26:129 | Figure | High | High | The token format is never shown. `Split('~')` is unexplained. Fig 25.1 adds little. | Replace it with an anatomy figure of JWT, disclosures and KB-JWT. |
| ch25:138; ch26:25, 169 | SD-JWT correctness | Med | High | No `typ: kb+jwt` and no `sd_hash`. | Explain the KB-JWT claims. Add a stripped-disclosure negative test. |
| ch26:81–107; CredentialLab.cs:79–80, 109–113 | SD-JWT interop | Med | Med-High | The KB-JWT requires `exp`, which RFC 9901 does not. No `iat` window is enforced. | Drop `exp` from the proof policy. Enforce an `iat` window plus the single-use nonce. |
| ch26:300; ch27:48, 145 | Revocation | Med | High | No status mechanism is named, and the companion has no status check. | Name Token Status List. Store the status reference in the receipt. |
| ch26:170, 300; CredentialLab.cs:32–40 | Issuer keys | Med | High | One certificate, no `kid` selection, no rotation overlap. | Resolve keys by issuer and `kid` against an allow-list, with two keys active during rotation. |
| ch26:91–93 | Code | Low | High | The verifier resolver returns a key that wraps the private key. | Give it a public-only key, as the companion does. |
| ch26:119–134 | Deliberate failure | Med | High | Untested: no KB-JWT, untrusted issuer, expired credential, over-disclosure. The wrong-issuer path throws an exception that `Reject` does not catch. | Add the cases and use `SecurityTokenInvalidIssuerException`. |
| ch26:178; CredentialLab.cs:119 | Book vs companion | Med | High | The companion matches the issuer's `sub` to the account, which creates a correlation handle. | Document the privacy cost, or bind the `cnf` thumbprint at enrolment. |
| ch26:160, 176, 178; Fig 26.1 | Copy / figure | Low | High | "programme" for software. In the figure, the challenge is loaded before the presentation. | Use "program" and reorder the figure. |
| ch25:43, 62–64 | SD-JWT completeness | Low | High | Salt entropy, decoy digests and linkability are not covered. | Add one paragraph. |
| ch27:3, 28, 112 | Identifiers | Med | Med | Reuses Maya's three-day story for R84. Adds EV84 and P84. | Drop "three-day". Say "Daniel's plan". |
| ch27:30–42; EvidenceStore.cs:105–112 | Evidence record | Med | High | The receipt has no tenant, `kid` or status reference. `ON CONFLICT DO UPDATE` overwrites history. | Add the fields and make receipts append-only. |
| ch27:85 | Code | Low | High | `TimeProvider` is the main test technique, with no listing. | Add a `FakeTimeProvider` listing. |
| ch28; 28:35 | Local dev currency | High | High | Aspire is never mentioned. | Add an Aspire against Compose decision. |
| ch28; tests/ | Integration testing | Med | High | No Testcontainers or `Aspire.Hosting.Testing`. | Mention both. |
| ch28:131 | Stale claim | Med | High | "cannot be completed by starting these containers alone", but `Test-ServiceMindProduction.ps1` runs the whole flow. | Replace the walkthrough with that run. |
| ch28:37, 42, 57 vs compose.integration.yaml:3 | Reproducibility | Low | High | The image tags differ from the text and are not pinned by digest. | Align them and pin by `@sha256`. |
| ch28; ch29:24; ch30:138 | Dev/prod parity | Med | Med | Differences between RabbitMQ and Service Bus are not covered. | Add a parity table and the Service Bus emulator. |
| ch29:13–24 | Host decision | Med-High | High | No App Service, AKS or Functions comparison. | Add half a page. |
| ch29:16 | Accuracy | Low | High | "Azure Database for PostgreSQL": Single Server was retired. | Say Flexible Server. |
| ch29:5, 99; pilot-foundation.bicep:9–11, 65–66; PILOT.md:17 | Identity / secrets | Med-High | High | The chapter promotes managed identity, but the pilot uses password logins in Key Vault plus a client secret. | Use Entra authentication on Flexible Server with a periodic password provider. |
| ch29:142–156 | Structure | High | High | **Checked.** Remediation, CMDB, PagerDuty and AADSTS90002 status text. | Move it to PILOT.md or an appendix. |
| ch29–31; pilot-app.bicep:57; PILOT.md:25 | Book vs companion | High | High | **Checked.** The pilot sets `ServiceMind__DeskOnly=true`. `messaging.bicep` is attached to no host. Nothing deploys the onboarding topology. | Add an onboarding pilot, or label Ch 29–30 as design walkthroughs. |
| ch29:43 | Service Bus | Med | High | Duplicate detection does not suppress redelivery, is not enabled, and cannot be enabled after the entity is created. | Reword, and decide in the template. |
| ch30:15, 42 | Networking | Med | High | Private endpoints require Service Bus Premium. | State the cost. |
| ch30:87–147 | Listing | Med | High | A 140-line listing indexes identities by array position. | Use named identities, and print an excerpt. |
| ch30:46–85, 171 | Messaging config | Low-Med | High | No TTL, dead-letter on expiry, duplicate detection or DLQ owner. | Show the values. |
| ch30:5, 177; eligibility.yml | IaC / CI | Med | High | No Terraform, azd or Aspire-publish comparison. CI never compiles Bicep. | Add the decision and `az bicep build`/`lint` in CI. |
| ch30:209–252 | OIDC | Low-Med | High | Vague subject claims. Actions pinned by tag. No apply job. | Show the subject, pin by SHA, add an apply job. |
| ch30:256–279 | Code | Med | High | Expand-and-contract with no SQL. | Print the SQL for each phase and a manifest. |
| ch30:258; pilot-app.bicep:105 | Zero downtime | Low-Med | High | Container Apps revisions and labels are not named. | Show a label-based canary. |
| ch30:322–326 | Structure | High | High | Content after the hand-off. | Fold it into the manifest section. |
| pilot-foundation.bicep:85–93 | Observability IaC | Med-High | High | No Log Analytics, App Insights or alerts. | Add them. |
| pilot-foundation.bicep:95–134 | Security | Med | Med-High | Data Protection keys on Azure Files under a shared key. | Blob storage with a Key Vault key wrap. |
| ch31:21–27; Demo.csproj | Observability | High | High | No OTel SDK, Meter or exporter. The companion has no OTel package. | Print `AddOpenTelemetry()` with Azure Monitor or OTLP. |
| ch31:29–44 | Trace propagation | High | High | `traceparent` is not carried through the outbox and consumer. | Add a section on the outbox column, the header and span links. |
| ch31:119–134 | Metrics / SLO | Med | High | The stage-age table has no implementation. | Show an `ObservableGauge` and one alert. |
| ch31:107–117 | DLQ | Low-Med | Med | Generic DLQ advice. | Add a Service Bus procedure. |
| ch31:146–162; ch32:120 | Structure / numbers | High | High | Remediation and paging content, with five different restore timings. | Delete it. Report one run. |
| ch31:134; Program.cs:105, 212–214 | Health | Low | High | Probes are explained with no code. | Print the existing lines. |
| ch31:103; ch32:80 | Resilience | Med | Med-High | No Polly or Http.Resilience, and the standard handler retries POST on timeout. | `DisableForUnsafeHttpMethods()` or a provider idempotency key. |
| ch32:11–17; pilot-foundation:68 | SLO / DR | Med | High | No error budget. RPO and RTO are never set. Geo-redundant backup is disabled. | Add a table for each store. |
| ch32:124–136 | Threat model | Med | High | No STRIDE, ASVS, prompt injection, supply chain, SSRF or DoS. | Map the rows to STRIDE and add the threats. |
| ch30/32; Dockerfile | Supply chain | Med | High | No SBOM, signing, NuGet audit or lock files. | Add a CI-steps subsection. |
| EvidenceStore.cs:28–39 | Abuse resistance | Low-Med | High | Challenge creation has no rate limit and no purge. | Add a per-account rate limiter and a purge. |
| ch32:116–122 | Relevance | Med | High | A service-desk load result in the restore chapter. | Keep one sentence and a link. |
| ch32:152–174 | Structure | High | High | **Checked.** About 1,000 words after the hand-off. | End at the hand-off. |
| ch32 | Chaos testing | Low-Med | Med | Manual drills only. | Name Chaos Studio and Toxiproxy. |
| ch25–32 | Prose | Med | High | Abstract and hedged ("selected" ×36, "actual" ×28). | Edit pass. |

### Structural proposals

1. Merge Ch 25 and 26. Reframe Ch 27 as "Time-bounded prerequisites in long-running work". About 5,900 words, 7% of the book, currently go to one credential.
2. Move all appended pilot material into a "Companion labs and pilot evidence" appendix.
3. Restructure Ch 28: the Aspire decision, runnable dependencies, the runnable full integration.
4. Make Ch 31 the OpenTelemetry chapter.
5. De-duplicate Ch 31 and 32 (Fig 31.1 and Fig 32.3 draw the same reconciliation).
6. Give security a fuller home in Ch 32.
7. Complete the Ch 29 mapping table, and either deploy that topology or label it as a design.

## Chapters 33–40 and Edition Notes

Scores: readability 5 · depth 4 · soundness 8.

| File:line | Category | Sev | Conf | Issue | Fix |
|---|---|---|---|---|---|
| ch35:159, 171–181; ch36:112, 122–136 | Structure | High | High | **Checked.** Uncommitted service-desk additions (VPN, Payroll, paging, "eleven gates") after the hand-off. | Move them to `benchmarks/pilot-local` and the guides. |
| ch36:128 | Accuracy | High | High | **Checked.** "ServiceMind trains its versioned model locally at startup" refers to the service-desk classifier, but sits in a chapter about local language models. | Delete it, or label it clearly. |
| ch33 title, :115 | FinOps | High | High | The "cost" chapter never puts a money figure on anything. | Add a cost-per-accepted-plan model, or retitle. |
| ch33:73–81 | Performance | High | High | Invented units only. No real BenchmarkDotNet table anywhere. | Run the pinned fixture. Print its table and a ServiceMind harness. |
| ch33:117–121 | Deliberate failure | Med | High | The failure is only imagined. | Ship the skewed benchmark method. |
| ch34 | Performance / decision | High | High | **Checked.** ReadyToRun is never mentioned. | Add an R2R build and say when it is enough. |
| ch34:121–123 | Performance / currency | High | High | No PGO trade-off, size, memory or Linux container result. | Add those columns and a container run. |
| REFERENCE-ARCHITECTURE:133 vs ch35:64 | Consistency | Med | High | ADR-06 promises memory and warm throughput, which are never measured. | Measure them, or narrow the ADR. |
| ch34:3, 104 | Accuracy | Med | Med-High | .NET 10 file-based apps default to `PublishAot=true`, which explains the JSON behaviour. | Explain that default. |
| ch34:65–78 | Deliberate failure | Med | Med | The missing-metadata failure is described, not run. | Ship a branch that fails under AOT only. |
| ch34:39–41 | Code | Med | High | The csproj and resolver wiring are not shown. | Print both. |
| ch33/34 | Positioning | Med | High | No MediatR, Mediator or Wolverine comparison. | Add a small table. |
| ch34:9–21 | Depth | Med | High | A source-generation chapter never shows generated source. | `EmitCompilerGeneratedFiles` and an excerpt. |
| ch35:37–42 | Statistics | Med | High | A paired design analysed unpaired. | Report the paired difference (median about 237 ms, bootstrap CI about 230–253 ms). |
| ch35:37–42; startup-powershell-observations.json | Statistics | Med | High | The rc.2 and 1.0.0 medians (83.3 against 60.5 ms) were swapped silently. | Show both runs and explain the shift. |
| ch35:42; startup-sinew-1.0.0-observations.json | Provenance | Med | High | No SDK, runtime, Sinew version or harness hash in the record. | Record them. |
| scripts/LabHttp.ps1 | Harness | Med | Med | 10 ms sleep polling can add about 16 ms of timer quantisation. No null-host baseline. | Read stdout by events and add a baseline. |
| benchmarks/Measure-Startup.ps1 | Harness | Low | High | One failed sample loses every sample. | Write a partial record in `finally`. |
| ch35:58–64 | Load testing | Med | High | Coordinated omission is not named. `measure-pilot.mjs` times from the actual send and skips arrivals. | Use open-loop tools and time from the scheduled start. |
| ch35:159, 171, 181 | Statistics | Med | High | p99 from 150 samples. Conflicting p95 values. | Add caveats. |
| ch35:175 | Statistics | Med | High | 18/18 against 16/18 is not significant. | Add the CI. |
| ch35:3, 66–76, 144–155 | Promise | Med-High | Med | Workflow performance is never measured. | Measure submission to usable on the durable host. |
| ch35/36:49–51 | Depth | Med | High | No Little's law. | Add L = λW. |
| ch36:45–55 | Code | Med-High | High | Backpressure with no mechanism. | Add a `System.Threading.RateLimiting` listing. |
| ch36 | Scaling / Azure | High | High | No KEDA rules. A queue-length scaler amplifies 429s from the provider. | Scale on oldest age and cap replicas against the quota. |
| ch36:61–63 | Messaging | Med | Med | "Give R42 its own ordered queue". | Use partition keys or sessions instead. |
| ch36:53 | Accuracy | Low | Med | Service Bus terminology applied to RabbitMQ. | Give each transport its own term. |
| ch36:67–75 | AI throughput | Med-High | High | No tokens per second, time to first token or Ollama admission settings. | Map them and report one figure. |
| ch36 | GC | Med | Med | No Server GC, DATAS or container limits. | Add a paragraph. |
| SINEW-FEATURE-COVERAGE.md vs ch36 | Consistency | Low-Med | High | The map claims streaming and caller deadlines, which the chapter does not cover. | Fix one or the other. |
| ch37:3–7 vs ch36:79, 114–120 | Continuity | Med-High | High | "two findings" from an experiment that was only specified. | Work the inference split and address the quota. |
| ch37:58–64 | Correctness | Med | Med | **Checked, downgraded from High.** The text asks for a "stable source position". It should warn that sequence positions can commit out of order. | Require a commit-ordered position, a safe mark, or an overlap window with an idempotent upsert. |
| ch37 | Evolution | Med | High | No architecture test. Strangler fig and expand-and-contract are not named. | Add one test and name the patterns. |
| ch36–40 | Code | High | High | Five chapters with no C# or SQL. | One listing each. |
| ch37:110–116 | Structure | Low | Med | Catalogue evolution is tangential. | Sidebar it, or move it to Ch 12. |
| ch38:19–29 | Decision framework | High | High | No reusable framework: no Conway, Team Topologies or cognitive load. | Add a decision-map figure. |
| ch38:58–66 | Tooling | Med | High | No contract tooling. | Mention PactNet and schema checks. |
| ch38:74 | Cross-part | Med | High | The pause is not sized against the backlog arithmetic. | Reuse `BacklogLesson`. |
| ch38:35–56 | Architecture | Low-Med | Med | A synchronous prerequisite brings back temporal coupling. | Quantify it. |
| ch39, :48 | Transfer | Med | High | IDs map one-to-one onto ServiceMind, with no artefact and no procurement-only rule. | Add the reservation SQL and one rule unique to procurement. |
| ch39:101 | Promise | Low-Med | Med | "Cancellation requires human agreement" is only touched on. | Add a 3-row rule. |
| ch40:121–127 | Ending | High | High | No portable synthesis. | Add "Questions that travel" and concrete future triggers. |
| ch40:117; ch36:79; ch38:7; EDITION-NOTES:40, 42 | Currency | Med-High | Med | Durable flows are still called specifications. | Point to `Test-ServiceMindProduction.ps1`. |
| ch40:15–23; ch39:15 | Identifiers | Low-Med | High | G1–G3, OR12, Q51, B51, OP51 and PO51 are not in the Reading Guide. | Add them, and rename OR12. |
| ch33–40 | Pacing | Low-Med | High | Formulaic structure. The same rule is restated in every chapter. | Vary the forms. Name the "original-operation rule" once. |
| ch33:18, ch34:63, ch36:51 | Prose | Med | Med | Abstract, nominalised lines. | Attach an instance or a number. |
| EDITION-NOTES:31 | Edition hygiene | Med | High | Internal status leaks into the reader edition. US spelling. | Remove it. |
| EDITION-NOTES:23–31 | Reader | Med | High | Service-desk labs are indexed against long chapter lists. | Group them under "Extended companion product". |
| EDITION-NOTES:97–104 | Index | Low | High | The ADR-01 revisit is not indexed. | Add a row. |
| ch35 various | Nits | Low | High | Median defined after use, `nameof` misuse, a stray space, ambiguous wording. | Fix each. |
| Figures 35.2, 36.2 | Figures | Low | Med | An arrow implies delivery while paused. The refusal path is missing. Every `accTitle` is just "Figure N.N". | Correct them. |
| artifacts/jit, artifacts/aot | Provenance | Low | Med | The local binaries match the rc.2 record, not the cited 1.0.0 one. | Keep the matching binaries. |

### Structural proposals

1. Clean up Ch 35 and 36 first.
2. Rebalance Part VII around real BenchmarkDotNet numbers, a third (R2R) build and a durable-host workflow run. Without that, Part VII does not earn four chapters.
3. In Ch 37, deliver Ch 36's hand-off and add an architecture test.
4. Give Ch 38 a whole-book decision map.
5. In Ch 39, have the reader decide first, then add one rule that exists only in procurement.
6. In Ch 40, add a "Questions that travel" synthesis.

## Companion code

Scores: alignment with the book 4 · code quality 4 · testability 2 · security 6. The build is clean (Nullable, TreatWarningsAsErrors, no warnings). The small projects follow the book: Lessons, Eligibility and Requests. ServiceMind.Demo holds 85% of the C# (7,972 of 9,407 lines) and follows almost none of it. **Checked:** 5,292 of those 7,972 lines are untracked in git.

### Scope

| Slice of `src/ServiceMind.Demo` | Lines | Share | How the chapters reference it |
|---|---|---|---|
| Onboarding core (Data, Features, Fulfilment, Hosting, Production, contracts) | 2,481 | 31% | No code listings. `guide/02` is linked from no chapter. |
| Desk tier (Equipment, ServiceDesk, Knowledge) | 1,360 | 17% | Only guide 06, linked twice. |
| ITSM suite (Operations, MajorIncidents, Analytics, Integrations, Inventory, Paging, Automation) | 3,840 | 48% | 39 prose links across 13 chapters. No code listings. |
| `Program.cs` | 291 | 4% | — |

Only 2 of 327 Demo types are named in chapters. Every book listing comes from Lessons, Eligibility and Requests, which are 15% of the C#.

### Findings

| File:line | Category | Sev | Conf | Issue | Fix |
|---|---|---|---|---|---|
| ServiceMind.slnx:3–6; the Demo folders | Modularity | High | High | "Modules" are folders in one assembly, so `internal` enforces nothing. Of the book's module names, only Fulfilment appears. | One project pair per module: `.Contracts` and an internal implementation. |
| Program.cs:77, 80–184 | Modularity | High | High | One `Sql` instance serves about 28 stores: one connection string, one role, one schema. | A data source or schema per module. |
| Production/PostgreSqlReadiness.cs:11–49; pilot-postgres-grants.sql:4–14 | Modularity / security | Med | High | 64 tables in `public`. The readiness probe hard-codes 39 table names. The web login has full CRUD on everything. | Schemas per module, grants per host role, a migration version per module. |
| DiscoveryStore.cs:140; IntegrationData.cs:48; MajorData.cs:76; RemediationStore.cs:113; BrokerMessaging.cs:184–187 | Modularity | High | High | Seven cross-folder write sites and 33 cross-folder table reads. | The owning module exposes a command or event. Add an architecture test over SQL literals. |
| Analytics/SlaStore.cs:22–24 | Modularity | Med | High | Analytics adds a foreign key and indexes to ServiceDesk's table. | Store IDs only across modules. |
| ServiceDesk/IncidentStore.cs:195, 217, 225 ↔ Paging/PagingStore.cs | Modularity | Med | High | A dependency cycle through static calls in one transaction. | Paging subscribes to incident events. |
| Integrations/RemediationStore.cs:36–47 | Modularity | Med | High | `Assess` reaches into three other stores plus raw SQL. | Read contracts in the owner's Contracts project. |
| Data/DemoStore.cs + WorkflowStore.cs + EvidenceStore.cs | Slices | High | High | One partial class of about 700 lines owns 16 tables covering Requests, Fulfilment, Timeline, Notifications, Evidence, the relay and fault controls. | Split it by module. Move fault controls into a simulator decorator. |
| Data/DemoStore.cs:204–207, 221–228 | Alignment | High | High | The approval transaction inserts Fulfilment's task rows, and Cancel rewrites them. Nothing consumes FulfilRequest or publishes ResourceProvisioned. | Fulfilment creates job O7 in its own consumer transaction. |
| Data/WorkflowStore.cs:79–100; DemoStore.cs:288–297 | Alignment | High | High | Timeline and Notifications are marker rows with a foreign key to the producer's outbox, and cannot be rebuilt. | Each module owns tables built from the event payload. |
| Production/BrokerMessaging.cs:12–19, 129–191 | Messaging | High | High | **Checked.** A double outbox: the business transaction writes a bespoke outbox and `OutboxTransfer` later re-stages it into Sinew. Ch 14 teaches joining the Sinew store in the business transaction. Payloads carry only a `SourceId` pointer. | Stage self-contained v1 payloads with `MessageStager` in the approval transaction. Delete `OutboxTransfer`. |
| BrokerMessaging.cs:111–116; WorkflowStore.cs:57–62 | Messaging | Med | High | The producer hard-codes three point-to-point recipients. | Publish RequestApproved to a topic. |
| Lessons/ProducerLesson.cs:63–75; Requests/RequestStore.cs:129–163; BrokerMessaging.cs:12–19 | Duplication | Med | High | Three message vocabularies. CancelOperation, ResourceProvisioned, ReleaseResource and ResourceReleased exist nowhere as wire contracts. | One set of v1 records in the module Contracts projects. |
| Lessons/ApprovalRaceLesson.cs; Requests/RequestStore.cs:109–142; DemoStore.cs:177–211 | Duplication | High | High | The approval lifecycle is implemented three times, and drift is visible. Ch 7's `Approval.Decide` exists in no source file. | One canonical Requests module. Point `lesson-sources.json` at it. |
| Eligibility/Core/RequestPolicy.cs:20; RequestStore.cs:37, 95; DemoStore.cs:154; IntakeAnalysis.cs:76 | Duplication | Med | High | The 1–7 day catalogue rule appears five times. | A single `CatalogueTerms`. |
| Requests/RequestStore.cs:82, 109–142; RequestActor.cs:26 | Alignment | Med | High | No HTTP retry receipt. The reviewer is hard-coded as "priya". | Add receipts and a reviewer-assignment table. |
| Features/IntakeAnalysis.cs:25–66; DemoStore.cs:113–115 | AI | High | High | No Analysis module, suggestion table or input version, so the ADR-04 stale-candidate rule is never exercised. | Analysis owns versioned suggestions, and Requests checks the input version. |
| Features/PlanSlices.cs:25–58 and 12 other slice files | Slices | High | High | 76 of 80 handlers are one-line pass-throughs to Store transaction scripts that return HTTP codes. | The handler orchestrates, a pure policy decides, the store performs a conditional commit. |
| DemoContracts.cs:75–81; Hosting/DispatchHttp.cs:7–13 | API | Med | High | `DemoReply(int Code, object Body)` is returned by 79 operations, with no OpenAPI. Every dispatch failure except Denied becomes a 500. | `Result<T>`, TypedResults, ProblemDetails, OpenAPI and a generated client. |
| MajorSlices.cs:25, 61; OperationsSlices.cs:48, 72; IntegrationSlices.cs:36; DeskSlices.cs:26 | Slices | Med | High | `ActOnX(string? Action)` commands multiplex intentions, so per-operation `[Access]` is lost. | One command per intention. |
| Features/OnboardingEndpoints.cs:10, 16–33, 43, 50–53, 68 | Slices / security | Med | High | Several routes call `DemoStore` directly, bypassing the Sinew access pipeline. | Route everything through the dispatcher. |
| Data/Sql.cs:17–59 | Performance | Med | Med | Synchronous ADO.NET and `Thread.Sleep` inside async handlers. | Use async APIs and `Task.Delay`. |
| Data/Sql.cs:39–58; RemediationStore.cs:160–163 | Concurrency | Med | Med | Correctness relies on SERIALIZABLE everywhere with retries, not on conditional writes, which contradicts ADR-02. | `WHERE revision=@expected`, check the row count, default to ReadCommitted. |
| WorkflowStore.cs:102–129, 173–181; WorkflowWorker.cs:42 | Concurrency / scale | Med | High | `SELECT … LIMIT 1` with no lease and one global advisory lock, so there is exactly one executor. | Leased claims with `FOR UPDATE SKIP LOCKED`, guarded updates and upserts. |
| WorkflowStore.cs:139–154 | Reliability | Med | High | Provider retries never become terminal. | Maximum attempts, then needs-attention plus an alert. |
| WorkflowWorker.cs:84–92; BrokerMessaging.cs:140 | Reliability | Med | Med | An unexpected exception stops the host. | Catch per item, mark poison, continue. |
| BrokerMessaging.cs:122–126; WorkflowStore.cs:73–74 | Messaging | Med | Med | Quarantined messages have no inspection or replay path. | Map the quarantine endpoint and alert on its count. |
| DemoStore.cs:45–55; BrokerMessaging.cs:138–144 | Operations | Low | Med | No pruning. One row per transaction with a 350 ms pause. | A retention job and a batched relay. |
| Program.cs:48–69, 125–139 | Operations | Med | High | Schema comes from 15 `CREATE TABLE IF NOT EXISTS` initialisers, with no versioned migrations. | A Migrator host with versioned scripts per schema. |
| Program.cs:22–291 | Composition | Med | High | A profile-by-role matrix, about 30 hand-built singletons and 58 ad hoc config reads with no options validation. | `AddX()` per module, `ValidateOnStart`, and separate Web, Worker and Migrator hosts. |
| Program.cs:156–190 | Security / alignment | High | High | The remediation and PagerDuty providers run in the web role. The production plan gives provider credentials only to the worker. | Execute effects in the Worker only. |
| Program.cs:212–214; whole repo | Observability | Med | High | No OpenTelemetry, no outbox-age or queue-age signal (ADR-03 requires both). `/health` always returns 200. | ServiceDefaults, an oldest-pending gauge, broker and relay health checks. |
| Production/ProductionProfile.cs:75 | Security | Med | Med | Data Protection keys unencrypted at rest. | Blob storage with a Key Vault key wrap. |
| ProductionProfile.cs:36; DemoStore.cs:117 | Security / alignment | Med | High | One configured reviewer for every plan. | Assign reviewers per catalogue item or Entra group. |
| DemoStore.cs:95, 117, 156, 236, 256; WorkflowStore.cs:113 | Security | Med | High | Fixture identities in production SQL, e.g. `COALESCE(a.reviewer,'priya')`. | Remove the fallbacks. |
| DemoContracts.cs:6–72 | Security | Med | High | 18 hand-rolled boolean role properties with fixture fallbacks. Sinew `Access.Policy` is unused in Demo. | Policy evaluators, plus resource checks in the domain policy. |
| Program.cs:199–205, 263–265; Dockerfile | Security | Med | High | In container mode, `X-Demo-Actor` identities are accepted from any IP. | A development-only auth handler. Refuse to start on a non-loopback bind. |
| Program.cs; IntakeAnalysis.cs:9 and 3 others | Security / resilience | Low | High | No rate limiting. Raw `new HttpClient`. | `AddRateLimiter`, `AddHttpClient` with resilience handlers. |
| tests/; .github/workflows/eligibility.yml:38–49; SINEW-FEATURE-COVERAGE.md:10, 22 | Testing | High | High | No .NET test project. Tests are 2,675 lines of PowerShell plus Playwright. The durable-stack checks are not in CI. The coverage map claims Sinew Validation and Testing usage the code does not have. | A test pyramid (see the main review). |
| DemoStore.cs:13; WorkflowStore.cs:7–30; WorkflowWorker.cs:110 | Testability | Med | High | Static `UtcNow`. Faults are simulated through production endpoints. | Inject `TimeProvider`. Use a simulator decorator. |
| Repository root | Quality | Low | High | No `Directory.Build.props`, `Directory.Packages.props` or `.editorconfig`. | Add them and a format gate. |
| RemediationStore.cs; AutomationStore.cs:150; Program.cs:148–190 | Quality | Low | High | Lines up to 439 characters, 22–25 positional SQL parameters, string states. | Formatter, named parameters, enums with CHECK constraints. |
| git status | Process | Low | High | **Checked.** 5,292 Demo lines are untracked, and CI references untracked scripts. | Commit to a separate branch before refactoring. |
| frontend/src/api.ts:13–40 vs DemoContracts.cs:32–72; wwwroot | Duplication | Low | High | The persona table is duplicated, and there are two UIs. | One UI, and personas served by the dev auth endpoint. |
| ch09 listings; ch14:120–150 | Alignment | Med | High | Readers never see a persisted Sinew slice that stages messages. | Take the Ch 9 and Ch 14 listings from the Requests module. |
| Features/StreamPlanProgress.cs:22–35 | Performance | Low | Med | Each SSE client polls every 350 ms. | Push through LISTEN/NOTIFY. |

