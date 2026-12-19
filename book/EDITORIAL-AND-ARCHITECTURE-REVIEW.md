# Editorial and architecture review, December 2026

> This review uses the forty-chapter numbering that preceded the December 2026 restructure to thirty-eight chapters. Its links point to the renamed chapter files.

This review covers the forty chapters, the front matter, the reference architecture and the companion source. Six independent reviewers each took one batch. Five covered chapter ranges and one audited the companion code against the architecture the book teaches. High-severity claims were then checked against the files. The [findings register](EDITORIAL-AND-ARCHITECTURE-REVIEW-FINDINGS.md) lists every finding with file and line, severity, confidence and a suggested fix. This document gives the synthesis, the proposed book structure and the proposed companion architecture.

This is an editorial planning document. It is not part of the reader edition.

## Verdict

The book's architecture is better than most of what it competes with. A decision is bound to the exact terms the reviewer saw. Work still owed is a durable record. Model output is only ever a proposal. Delegated permission is the intersection of what the user and the agent may each do. Recovery reasons about which facts survive and which must be found again. Each of these ideas runs from Maya's stale Approve button to the last chapter.

The weaknesses lie in how the material is delivered, how current it is, and how far its scope has spread, not in the reasoning.

| Batch | Readability | Technical depth and currency | Architectural soundness |
| --- | --- | --- | --- |
| Front matter, chapters 1–8 | 5 | 4 | 7 |
| Chapters 9–16 | 5 | 6 | 8 |
| Chapters 17–24 | 5 | 4 | 8 |
| Chapters 25–32 | 5 | 5 | 8 |
| Chapters 33–40 | 5 | 4 | 8 |

The companion code audit used its own scale: alignment with the book 4, code quality 4, testability 2 and security 6.

Every batch was scored 5 for readability, so the cause is the house style, not any one chapter. Depth and currency are low in every part for one shared reason: the mainstream .NET tooling a reader in 2026 expects is missing.

## What to preserve

- **The stale-approval spine.** "Changing a single number has turned an ordinary form into an architecture problem" is the best opening idea in the book. It pays off for forty chapters.
- **Labs designed to fail.** Three fault variants are wired into the lesson suite's `verify` command: `race-without-revision-guard`, `producer-early-commit` and `consumer-shared-inbox`. Chapter 15 consumes the actual file that Chapter 14 produced. Every listing checked in Chapters 9–16 matches the companion line for line.
- **Authority separation in Part IV.** The candidate contract rejects `approved`. A stale analysis is rejected by its input version. A direct approval call is denied whatever tools the agent holds. Delegated permission is an intersection. This is more correct than most current agent material.
- **Time and recovery reasoning.** Chapter 27's rule that "If expiry is 10:00, evidence is no longer current at 10:00", the four-policy table and Figure 27.2. Chapter 31's "A missing span cannot prove an attempt never ran". Chapter 32's point that a restore cannot rewind the provider. Chapter 38's "A database fencing token cannot retract a request already accepted". Chapter 40's three gates.
- **Measurement honesty.** The Chapter 35 release-note challenge ("about 240 milliseconds sooner") and the rule against summing independent p95 values teach what a number means.

## Six problems that cut across the book

### 1. Scope drift between the book and the companion

The two have drifted apart in opposite directions.

**The chapters are acquiring service-desk material.** The current uncommitted edits add about 190 lines to 21 chapters. Most of it describes the IT service management product: VPN incidents, Payroll, PagerDuty, CMDB, remediation, SLA calendars and "eleven release gates". The text often sits *after* the paragraph that hands off to the next chapter, in chapters 12, 15, 17, 18, 23, 24, 29, 30, 31, 32, 35 and 36. Chapter 32 continues for about 1,000 words after its hand-off. Chapter 29:154 reports a cached-tenant failure with an Entra error code. EDITION-NOTES:31 reports a blocked authentication state. Both break the plan's rule that editorial status stays out of the reader edition. "Remediation" now appears in 9 chapters, "VPN" in 6 and "PagerDuty" in 4. Chapter 36:128 says "ServiceMind trains its versioned model locally at startup". That sentence refers to the service desk's classifier, but it sits in a chapter about local language models.

**The chapters also describe implemented behaviour as a future design.** Chapters 13–17, 19, 22–24, 28 and 40 call these "design walkthroughs" or "specifications", although the companion already implements them:

- `Production/BrokerMessaging.cs` runs Sinew with PostgreSQL and RabbitMQ.
- `Fulfilment/WorkflowWorker.cs` handles lost replies and release.
- `Features/IntakeAnalysis.cs` is a hardened Ollama adapter.
- `Production/ProductionProfile.cs` validates Entra tokens.
- `scripts/Test-ServiceMindProduction.ps1` verifies an approval that committed during a RabbitMQ outage.

**Recommendation.** Adopt three rules.

1. A chapter ends at its hand-off paragraph.
2. Companion material appears in one fixed "Companion lab" box of at most two sentences, with no new role names.
3. Service-desk material moves to the lab guides or a "Companion labs and pilot evidence" appendix.

Then update every chapter that calls implemented behaviour a walkthrough. Print an excerpt from the implementation, and use its real failure as the chapter's deliberate failure.

### 2. The 2026 .NET ecosystem is missing

A search of all forty chapters finds no mention of any of these:

| Missing | Where a reader expects it |
| --- | --- |
| .NET Aspire (AppHost, ServiceDefaults, dashboard, testing) | 4, 28 |
| OpenTelemetry (ActivitySource, Meter, trace context through the outbox, GenAI conventions) | 31, 23 |
| Microsoft.Extensions.AI (`IChatClient`, `GetResponseAsync<T>`, evaluation) | 18–20 |
| Model Context Protocol, Agent Framework, `AIFunction` | 22–23 |
| pgvector, Microsoft.Extensions.VectorData, hybrid search | 21 |
| MediatR, the source-generated Mediator, Wolverine, MassTransit, NServiceBus, Brighter, CAP | 3, 9, 14 |
| Durable Task, Dapr Workflow, Temporal | 17 |
| Testcontainers, xUnit, architecture tests (NetArchTest, ArchUnitNET) | 8, 28, 37 |
| Polly, Microsoft.Extensions.Http.Resilience, System.Threading.RateLimiting | 31, 32, 36 |
| ReadyToRun as the simpler alternative to Native AOT | 34 |
| KEDA scale rules in Azure Container Apps | 36 |
| At-least-once delivery, publisher confirms, poison messages, CloudEvents, AsyncAPI | 12–15 |
| OWASP LLM Top 10, STRIDE, SD-JWT VC, OpenID4VP, Token Status List | 21, 25–26, 32 |
| C4 model, Conway's law, strangler fig | 1, 4, 37–38 |

EF Core appears once, and only as something the code avoids. Sinew appears in 21 chapters and is never compared with anything.

The book does not need to adopt these tools. It needs to name them, compare them with its own choice and say when the alternative wins. That follows the plan's own rule that every chapter weighs a credible simpler alternative. A reader browsing Chapter 1 today sees no C#, no familiar library names and an unexplained library. They may conclude the book is niche.

**Recommendation.** Add a "Why Sinew, and what you would use instead" sidebar to Chapter 3 or 9. It should compare discovery mechanism, AOT and trimming safety, outbox and inbox semantics, transports and licence. MediatR's 2025 licence change gives a natural opening: present Sinew as one answer to "what after MediatR?". Then give each chapter in the table above one decision paragraph or table naming the mainstream option.

### 3. Too much abstraction for the amount of code

| Measure | Value |
| --- | --- |
| Chapters with no code listing | 13 of 40 (1, 2, 4, 8, 11, 18, 29, 32, 36, 37, 38, 39, 40) |
| C# listings in the whole book | About 23 |
| C# before Chapter 5 | None |
| Bolded definitions before the first runnable code | About 100 |
| Mean sentence length | 11–13 words in every chapter |
| Highest identifier density (R42, D4, M9, O7, E9 and so on, per 1,000 words) | Ch 17: 31.8 · Ch 14: 21.6 · Ch 15: 19.1 · Ch 40: 15.7 · Ch 27: 13.2 |

Short sentences are not a problem in themselves. The difficulty is the combination: short declarative sentences, abstract nouns as subjects ("owner" appears 57 times in Chapters 1–8, "boundary" 36, "authority" 21, "promise" 19) and few connectives. The reader has to rebuild the causal chain. A typical example is "Scheduling must share the relevant business transaction when both belong to one promise." The same idea with concrete actors reads better: "Save Priya's reminder in the same transaction as P12's approval, or a crash can lose one without the other."

Basic terms are also defined for an audience that already knows them: HTTP, terminal, process, SDK and browser. Other terms are defined more than once. "Policy" gets three different definitions in Chapters 1, 3 and 7.

**Recommendation.**

- Give every chapter at least one listing, and finish with a "Run, expect, break" block.
- Use a name with an identifier at first use in every section ("Priya's decision, D4").
- Introduce K7, O8, M10 and M11 at first use, not in tables up front.
- Replace the Reading Guide's identifier table with a timeline and a cast list.
- Do one prose pass that adds "because" and "so" connectives and makes people and records the subjects of sentences.
- Move platform basics to an "If you are new to .NET" appendix.

### 4. Topics a senior reader will look for and not find

- **Testing.** No chapter covers testing strategy. The book has no xUnit project, Testcontainers, architecture tests, contract tests or test pyramid. The companion is tested only by PowerShell scripts and Playwright. A failure-first architecture book is well placed to own this topic.
- **Broker fundamentals.** Part III teaches messaging with almost no broker in it. At-least-once delivery is never named. Publisher confirms, the mandatory flag, poison messages, dead-letter queues and quorum-queue delivery limits are missing. A RabbitMQ requeue with no delivery limit loops forever.
- **Tracing across the outbox.** The central observability problem in an event-driven system is carrying `traceparent` from the commit, through the relay, into the consumer with a span link. Nothing explains it.
- **An AI threat model.** Prompt injection gets one sentence. Part IV already teaches the controls: trusted context, the exact-field contract, filtering by permission before the prompt, and run budgets. Mapping them to the OWASP LLM Top 10 would make it current at almost no cost.
- **Decision frameworks.** Chapter 17 says "Before choosing a saga library, write the transitions" but never names one. Chapter 38 has no reusable decision map for microservices. Chapter 33, on the cost of architecture, never puts a money figure on anything.

### 5. Correctness issues to fix before the next pass

These were checked against the files. The register lists the rest.

| Where | Issue |
| --- | --- |
| GLOSSARY.md:37, ch11:120 | CQRS is defined as separating operations that change state from operations that return information. That is CQS (Meyer). CQRS means separate write and read models. |
| ch14:126–133 | Sinew's `PublishAsync` falls back to "a short transaction of its own" when no transaction is current. Dropping the `transactions.Use(...)` line silently recreates the early-commit bug the chapter warns about. Add a warning and a rollback test. |
| ch14:180 | "Confirmed the send under its configured contract" leaves out publisher confirms, persistent mode and the mandatory flag. RabbitMQ confirms an unroutable message and then drops it. |
| ch15 | No poison-message or dead-letter path. Sinew retries a thrown `InvalidDataException` up to `MaxDeliveryAttempts`. Inbox and outbox retention are off by default, so the tables grow without bound. |
| ch19:69 | The constrained-decoding schema allows only `database.dev`, so "I do not need a database" cannot be expressed. The Chapter 20 catalogue check can never fail on live output. |
| ch26:81–107 | The proof policy requires `exp` on the key-binding JWT. RFC 9901 requires `iat`, `aud`, `nonce` and `sd_hash`. Conforming wallets that omit `exp` would be rejected. |
| ch29:43 | Service Bus duplicate detection drops repeated *sends* by MessageId. It does not suppress redelivery. It is not enabled in `messaging.bicep` and cannot be enabled after the entity is created. |
| ch34 | ReadyToRun never appears. The JIT control is plain JIT, so the comparison omits the credible simpler alternative. |
| ch37:58 | The watermark text is sound in principle. It should warn that positions taken from a sequence can commit out of order, so a reader resuming at 42 can miss a late commit at 41. Medium severity. |
| ch07:81 vs `RequestStore.cs:116` | The lesson returns `Hidden` for self-approval. The companion returns `403 self-approval`. |
| ch07:176 | D4 is used for the first time with no introduction. |
| ch05 | The "traditional layered" tree already contains `Ports/IApprovalStore.cs`. That is Onion or Clean, so Chapter 7's inversion is not new. |
| ch13:50, ch24:34 vs `Program.cs:44` | `/requests/R42/approve` against the real route `/requests/{id}/approval`. |
| `BrokerMessaging.cs:110–115` vs ch11, REFERENCE-ARCHITECTURE | The verified path stages one contract per recipient (`TimelineDelivery`, `NotificationDelivery`). The book teaches one fact fanned out to independent subscriptions. |

### 6. Companion security

Both of these were checked in the source. Chapter 23 describes exactly these risks as threats to design against.

- **Confused deputy in the assistant read path.** In production the assistant has no `ActingFor`. `Data/DemoStore.cs:129` enforces the acting-for check only when `actor.IsFixture` is true. The assistant can therefore read any plan that has a grant, whoever it is talking to. Bind the conversing user through on-behalf-of or token exchange. Enforce acting-for in every profile and add a negative test. Severity High, confidence Medium.
- **The client application is never checked.** `Production/ProductionProfile.cs:150–155` maps any delegated token with the `ServiceMind.Access` scope to `CallerKind.User`, and never inspects `azp` or `appid`. Suppose a second client application could obtain that scope. Then an on-behalf-of token it holds for Priya would carry her Reviewer role and could approve. Allowlist the browser client and map other clients to `Agent`. Whether this is exploitable depends on the Entra app registration. Severity High, confidence Medium.

The register also lists:

- Database logins with passwords stored in Key Vault, although the chapters present managed identity as the way to avoid secrets.
- Data Protection keys on Azure Files under a shared key.
- No rate limit or purge on challenge creation.
- Evidence receipts that are overwritten rather than appended.

## Proposed book structure

Merging overlapping chapters and adding the two missing topics gives 38 chapters. This changes the proposal's fixed list of forty titles, so it is the author's decision.

| Part | Proposed chapter | From | Main change |
| --- | --- | --- | --- |
| I | 1. The architecture behind a simple request | 1 + 2 | Compress into one chapter. Add a 15-line C# taste (`Case`, `Terms(Revision)`, `Decision`) and quality scenarios for each operation. |
| I | 2. Introducing ServiceMind | 3 | A real tour: repository map, end-state container view, stack box, the Sinew sidebar. Move the SDK primer to an appendix. |
| I | 3. Choosing an architecture for a greenfield .NET application | 4 | Name C4 and Conway. Add Status and Date to the ADR. Show the initial solution tree. |
| II | 4. Rethinking layered architecture | 5 | A true N-layer "before" with a fat service and a DbContext, plus a table of files touched: layered against slice. |
| II | 5. Vertical slices | 6 | Slice code, a feature tree and a section on the costs of slices. |
| II | 6. Slices with Clean and Hexagonal principles | 7 | The Hexagonal → Onion → Clean lineage. Align the verdicts with the code. |
| II | 7. Designing and enforcing a modular monolith | 8 | Projects, `internal` types, a schema and database role per module, one architecture test. |
| II | 8. The first complete feature with Sinew | 9 | Rebuild it on the Requests module. Compare Sinew with its alternatives. Add Run, Expect and Break. |
| II | 9. Business rules, approvals and concurrency | 10 | Trim to about 3,500 words. Compare with an EF Core concurrency token and with ETag and If-Match. Name write skew. |
| III | 10. Messages and their contracts | 11 + 12 | CQS against CQRS, the real CloudEvents envelope, versioning rules, consumer-driven contracts. |
| III | 11. Handing off work: the HTTP promise and delivery guarantees | 13 | Broker fundamentals for RabbitMQ and Service Bus. Name at-least-once delivery. Idempotency-Key semantics. |
| III | 12. The transactional outbox | 14 | An ecosystem decision record, polling against change data capture, a run on the real stack. |
| III | 13. Inboxes, idempotency and failure policy | 15 | Poison messages and dead-letter queues, retention sizing, concurrent duplicates. |
| III | 14. Eventual consistency, ordering and projections | 16 | A runnable out-of-order lesson and the upsert SQL. |
| III | 15. Sagas, compensation and long-running processes | 17 | Move the P12 coordinator here. Add a durable-engine decision table. |
| IV | 16. Where AI belongs | 18 | Open with a placement taxonomy (suggest, draft, act with approval). Evaluate with Microsoft.Extensions.AI.Evaluation. |
| IV | 17. Obtaining and validating structured model output | 19 + 20 | `IChatClient`, local runners, `GetResponseAsync<T>`, strict JSON options. |
| IV | 18. Retrieval and knowledge boundaries | 21 | pgvector through VectorData with the access filter inside the query. Present "select, don't generate" as the simpler alternative. |
| IV | 19. **New:** Exposing application capabilities as tools | none | `AIFunction` and a Model Context Protocol server over Sinew queries with `[Access(Callers = Agent)]`. |
| IV | 20. Coordinating a plan with a bounded assistant | 22 | Separate the workflow from the agent. Add one event-triggered assistant action. |
| V | 21. Identity and authorisation boundaries | 24 | Resource-based authorisation in ASP.NET Core, a fallback policy, row-level security, a ReBAC decision. |
| V | 22. Governing agent identity, capabilities and approval | 23 | On-behalf-of and token exchange, Entra Agent ID, MCP authorisation, approval digests, the OWASP LLM threat model. |
| V | 23. Accepting verifiable evidence from outside your boundary | 25 + 26 | SD-JWT VC, OpenID4VP, Token Status List and the simpler alternatives. |
| V | 24. Time-bounded prerequisites in long-running work | 27 | Generalise from credentials to expiring grants and approvals. |
| VI | 25. A reproducible local environment | 28 | Decide between Aspire and Compose. Run the full integration on the real stack. |
| VI | 26. **New:** Testing the architecture | none | Policy unit tests, integration tests with Testcontainers or Aspire, contract tests, architecture tests as fitness functions, fault injection, evaluation tests. |
| VI | 27. Mapping the reference architecture to Azure | 29 | Choose between Container Apps, App Service and AKS. Managed identity all the way to PostgreSQL. |
| VI | 28. Infrastructure as code and deployment | 30 | Bicep against Terraform and azd, expand-and-contract SQL, workload identity federation, supply chain. |
| VI | 29. Observability with OpenTelemetry | 31 | Traces through the outbox, Meters for the age of each stage, Azure Monitor. |
| VI | 30. Reliability, security and production readiness | 32 | STRIDE, ASVS, a disaster-recovery table for each store, repeatable chaos drills. |
| VII | 31. The cost of application architecture | 33 | A real BenchmarkDotNet table and a model of cost per accepted plan. |
| VII | 32. Source generation, Sinew and Native AOT | 34 | Add ReadyToRun, size, memory and a Linux container run. |
| VII | 33. Measuring application and workflow performance | 35 | Open-loop load, paired statistics, a measured workflow on the durable host. |
| VII | 34. Scaling event consumers and AI workloads | 36 | KEDA rules capped by the provider quota, rate limiters, Little's law, tokens per second. |
| VIII | 35. Evolving the modular monolith | 37 | Name the strangler fig and expand-and-contract. Add an architecture test that prevents regression. |
| VIII | 36. When to introduce microservices | 38 | A decision map from changed constraint to response. |
| VIII | 37. Applying the architecture to another business domain | 39 | One rule that exists only in procurement, and the reservation SQL. |
| VIII | 38. Architectural lessons and future evolution | 40 | A "questions that travel" table and concrete triggers for future change. |

Two ordering changes matter more than the merges.

- **Teach identity before agent governance.** Chapter 23 already relies on Chapter 24 ("The fuller treatment in Chapter 24"). Moving general identity ahead of agent governance lets the agent chapter build on on-behalf-of and token exchange.
- **Make Chapter 9 the first build.** Chapter 6 already sends a persisted command through Sinew, then Chapter 9 returns to the stateless query. With the swap, "first complete feature" becomes true.

## Proposed companion architecture

### What the code shows today

The small projects follow the book. Lessons is the source of ten chapter listings, and every listing checked matches it. Eligibility is the AOT host, and Requests is the persistent SQLite API. ServiceMind.Demo holds 85% of the C#, 7,972 of 9,407 lines, and follows very little of the book's architecture.

| Measure | Value |
| --- | --- |
| Demo lines untracked in git | 5,292 of 7,972 |
| Demo code that is the IT service management suite (CMDB, paging, SLA, major incidents, remediation, automation) | 48% |
| Demo types named anywhere in the chapters | 2 of 327 |
| Chapters that link the onboarding demo guide (`guide/02`) | 0 |
| Handlers that are one-line pass-throughs to a Store class | 76 of 80 |
| Implementations of the approval lifecycle | 3 (Lessons, Requests, Demo) |
| .NET test projects | 0 (2,675 lines of PowerShell, plus Playwright) |

The Demo contradicts the book in six specific ways.

- **Modules are only folders in one assembly.** One `Sql` instance serves about 28 stores, and all 64 tables live in `public`. The audit found 7 places that write another module's tables and 33 that read them. Of the book's five module names, only Fulfilment appears.
- **There is a double outbox.** The business transaction writes a bespoke outbox, and `OutboxTransfer` later polls it and re-stages rows into Sinew. Chapter 14 teaches the opposite: join the Sinew store to the business transaction. The payloads carry only a pointer back into the producer's database, so consumers must share it.
- **Approval writes another module's tables.** The approval transaction inserts Fulfilment's task rows directly. Timeline and Notifications are marker rows keyed to the producer's outbox, so neither owns a projection that could be rebuilt.
- **There is no Analysis module.** The candidate is a JSON blob with no input version. The ADR-04 rule against accepting a stale candidate is therefore never exercised.
- **Correctness rests on SERIALIZABLE retries.** Writes do not use conditional updates, which contradicts ADR-02. Work is claimed with `SELECT … LIMIT 1` under one global advisory lock, which allows exactly one fulfilment executor.
- **The web role holds provider credentials.** The remediation and paging providers run there, although the production plan gives provider credentials only to the worker.

### Target structure

```text
ServiceMind.slnx · Directory.Build.props · Directory.Packages.props · .editorconfig
src/
  Aspire/ServiceMind.AppHost             PostgreSQL, RabbitMQ, optional Ollama, web, worker, migrator, frontend
  Aspire/ServiceMind.ServiceDefaults     OpenTelemetry, health, resilience, outbox and queue-age meters
  Hosts/ServiceMind.Web                  Entra authentication and endpoints; writes Requests and Analysis
  Hosts/ServiceMind.Worker               relay, consumers, provider adapters (the only host with provider credentials)
  Hosts/ServiceMind.Migrator             versioned SQL for each schema, under its own database identity
  Hosts/ServiceMind.Eligibility          unchanged Native AOT host
  BuildingBlocks/ServiceMind.SharedKernel   TenantId, CaseId, OperationId, Revision, Result<T>, Error
  Modules/Requests/
    ServiceMind.Requests.Contracts       FulfilRequestV1, RequestApprovedV1, CancelOperationV1, ReleaseResourceV1, IRequestsReader
    ServiceMind.Requests                 internal
      Domain/       ApprovalPolicy (the Chapter 7 listing), CaseLifecycle, CatalogueTerms — no I/O references
      Features/     SubmitRequest · AcceptTerms · ApproveRequest · CancelRequest · ReadRequest · PresentEvidence
      Consumers/    ResourceProvisionedConsumer · SuggestionReadyConsumer
      Persistence/  IRequestsStore (conditional commit) · NpgsqlRequestsStore · Migrations/requests_0001.sql
      RequestsModule.cs                  AddRequestsModule() and MapRequestsEndpoints()
  Modules/Analysis/                      suggestions(input_version, extractor_version); rules and model extractors
  Modules/Fulfilment/                    jobs, attempts, leases, releases, P12 coordinator; simulator and Azure providers
  Modules/Notifications/                 delivery jobs, own inbox scope
  Modules/Timeline/                      activity projection, rebuildable from authorised history
lessons/ServiceMind.Lessons/             unchanged SQLite mechanism lessons
samples/ServiceMind.ServiceDesk/         the IT service management suite, with its own solution (or a separate repository)
frontend/                                onboarding workspace only, with a generated OpenAPI client
tests/
  Requests.UnitTests                     policy, lifecycle and catalogue, using FakeTimeProvider
  Modules.IntegrationTests               Testcontainers with PostgreSQL and RabbitMQ: conditional commit, outbox rollback, inbox dedupe, broker outage
  ContractTests                          JSON snapshots of every v1 message
  ArchitectureTests                      module isolation, a Domain with no infrastructure, [Access] on every command
  Api.Tests                              WebApplicationFactory, an OpenAPI snapshot, ProblemDetails
  e2e/                                   Playwright for the five reference-architecture scenarios only
```

```mermaid
flowchart LR
    accTitle: Proposed companion runtime
    accDescr: The Aspire AppHost starts Web, Worker and Migrator. Web hosts Requests and Analysis and commits business rows and outbox rows in one transaction in their own schemas. The Worker relays outbox rows to the broker and hosts Fulfilment, Notifications and Timeline consumers, each with its own schema and inbox. Only the Worker calls providers. Every host exports OpenTelemetry to the dashboard or Azure Monitor.
    subgraph Web[ServiceMind.Web]
      RQ[Requests module]
      AN[Analysis module]
    end
    subgraph Worker[ServiceMind.Worker]
      RL[Relay]
      FU[Fulfilment module]
      NO[Notifications module]
      TL[Timeline module]
    end
    subgraph PG[PostgreSQL]
      S1[requests schema + outbox]
      S2[analysis schema]
      S3[fulfilment schema + inbox]
      S4[notifications schema + inbox]
      S5[timeline schema + inbox]
    end
    RQ --> S1
    AN --> S2
    S1 --> RL --> MQ[RabbitMQ or Service Bus]
    MQ -->|FulfilRequest v1| FU --> S3
    MQ -->|RequestApproved v1 topic| NO --> S4
    MQ -->|RequestApproved v1 topic| TL --> S5
    FU -->|provider credentials| PR[Provider]
    FU -->|ResourceProvisioned v1| MQ
    MQ --> RQ
    Agent[Assistant over MCP] -->|on behalf of user| RQ
    Web -. OTLP .-> OT[Aspire dashboard or Azure Monitor]
    Worker -. OTLP .-> OT
```

*The proposed runtime. Each module writes only its own schema, and each host has a database role granted only the schemas of the modules it runs. Only the Worker holds provider credentials. Approval commits the decision and the outgoing messages in one transaction, with no second outbox.*

### What a slice should look like

The handler orchestrates, a pure policy decides, the store performs one conditional commit, and Sinew stages the messages inside the same transaction. This is the Chapter 7 and 10 design, made executable.

```csharp
[Access(Callers = CallerKinds.User, Policy = RequestsPolicies.Reviewer)]
public sealed record ApproveRequest(CaseId Id, int ExpectedRevision, string RetryKey)
    : ICommand<Result<ApprovalReceipt>>;

internal sealed class ApproveRequestHandler(IRequestsStore store, MessageStager stager,
    ICallerContextAccessor caller, TimeProvider clock) : ICommandHandler<ApproveRequest, Result<ApprovalReceipt>>
{
    public async ValueTask<Result<ApprovalReceipt>> HandleAsync(ApproveRequest cmd, CancellationToken ct)
    {
        var reviewer = Reviewer.From(caller.Current);
        await using var uow = await store.BeginAsync(reviewer.Tenant, ct);       // one transaction, Sinew store joined
        if (await uow.FindReceiptAsync(reviewer, cmd.Id, cmd.RetryKey, ct) is { } prior)
            return prior;                                                         // lost HTTP reply, same answer

        var verdict = ApprovalPolicy.Decide(reviewer, await uow.FindAsync(cmd.Id, ct), cmd.ExpectedRevision);
        if (verdict is Verdict.Hidden) return RequestErrors.NotFound;           // 404, same as a missing case
        if (verdict is Verdict.Refresh) return RequestErrors.StaleRevision;     // 409, Priya reopens the case

        var decision = Decision.Create(cmd.Id, reviewer, cmd.ExpectedRevision, clock.GetUtcNow());  // D4 and O7
        if (!await uow.TryApproveAsync(decision, ct))                           // UPDATE … WHERE review_revision = @expected
            return RequestErrors.StaleRevision;

        await stager.StageAsync(uow.Messages, FulfilRequestV1.From(decision), ct);     // M9
        await stager.StageAsync(uow.Messages, RequestApprovedV1.From(decision), ct);   // E9
        var receipt = await uow.SaveReceiptAsync(reviewer, cmd.RetryKey, decision, ct);
        await uow.CommitAsync(ct);                                              // all or nothing
        return receipt;
    }
}
```

This skeleton is illustrative. Confirm the staging call shapes against Sinew 1.0.0's `MessageStager` before printing it.

### Migration phases

| Phase | Work | Done when |
| --- | --- | --- |
| 0. Stabilise | Commit the untracked IT service management work to its own branch. Add build props, central package management, `.editorconfig` and a format gate. Create the test projects. Put the Requests and durable-stack checks in CI. Add architecture tests with a baseline allowlist, and remove entries from it over time. | CI runs .NET tests. No code is untracked. |
| 1. Cut scope | Move Equipment through Automation (about 5,200 lines), their React pages, Playwright specs and guides 03–14 to `samples/ServiceMind.ServiceDesk`, or to a separate repository. Replace the chapter asides with one pointer, best placed in Chapter 39. | The onboarding solution builds without the service desk. |
| 2. One Requests module | Promote `ServiceMind.Requests` to `Modules/Requests` on PostgreSQL. Add `ApprovalPolicy`, retry receipts, typed results and direct Sinew staging. Port the Demo's plan, grant, evidence and cancellation behaviour behind parity tests. Then delete the duplicates. | `lesson-sources.json` for Chapters 6, 7, 9, 10 and 14 points at module files. |
| 3. Split DemoStore | Create Fulfilment (leases, maximum attempts, needs-attention state, quarantine endpoint), Timeline and Notifications (owned projections, topic subscription) and Analysis (versioned suggestions). Add the missing v1 contracts. | Architecture tests find no writes across module boundaries. |
| 4. Hosts and operations | Add the Aspire AppHost and ServiceDefaults. Split Web, Worker and Migrator. Move provider credentials to the Worker. Add per-schema roles, versioned migrations, encrypted Data Protection keys, options validation and rate limiting. | The five design-review scenarios pass on Testcontainers and on Aspire. |
| 5. API and UI | Add OpenAPI with a generated TypeScript client and a development-only persona handler in place of `X-Demo-Actor`. Keep one UI. | The frontend has no hand-typed API types. |
| 6. Book sync | Chapter 9 prints the ApproveRequest slice, Chapter 14 the module's staging code and Chapter 15 the FulfilRequest consumer. Link the demo guide from Chapters 3 and 9. | Every chapter that runs code names its file in the module. |

Delete these outright once their replacements exist:

- `DemoReply`
- The dual-dialect `Sql` wrapper
- The bespoke outbox and `OutboxTransfer`
- Fault injection in production endpoints
- The 39-table readiness probe
- The vanilla `wwwroot` pages
- The `DemoActor` role booleans

## Proposed reference-architecture additions

The current ADR-01 to ADR-06 remain sound. Add five decisions the chapters already imply but never record.

| Decision | Choice to record | Alternative and trigger |
| --- | --- | --- |
| ADR-07 · Data access | Raw SQL for the guarded writes and outbox joins, because each conditional commit must be visible on the page. | EF Core with a concurrency token and `ExecuteUpdateAsync` when the team already standardises on it. Show the equivalent guarantee once. |
| ADR-08 · Local orchestration | .NET Aspire AppHost for local dependencies, service discovery and the OpenTelemetry dashboard. | Compose when readers must avoid the Aspire workload, or when the deployment target is not .NET-aware. |
| ADR-09 · Observability | OpenTelemetry everywhere. `traceparent` is stored with each outbox row and restored by the consumer as a span link. Durable operation records remain the source of truth. | A vendor agent alone, when cross-broker traces are not required. |
| ADR-10 · Agent tools | Sinew queries exposed as Model Context Protocol tools with `[Access(Callers = Agent)]`. The agent acts on behalf of the conversing user through token exchange. | In-process `AIFunction` only, when no external agent host consumes the tools. |
| ADR-11 · Boundary enforcement | One project per module with `internal` types, a schema and database role per module, and architecture tests in CI. | Folders and code review alone, for a single small team. Revisit when a second team writes to the codebase. |

## Prioritised plan

| Priority | Work | Why now |
| --- | --- | --- |
| P0 | Stop adding service-desk material to chapter bodies. Move what is there to the guides or an appendix, and end every chapter at its hand-off. | The cheapest readability gain, and it stops the drift from growing. |
| P0 | Fix the correctness issues in problem 5 and the companion security issues in problem 6. | Reviewers and readers will find them first. |
| P0 | Relabel chapters that call implemented behaviour a walkthrough, and print the real excerpts. | The companion is now the book's best evidence. |
| P1 | Add the Sinew positioning sidebar and one mainstream-alternative paragraph in each chapter listed in problem 2. | This decides whether a browsing buyer trusts the book. |
| P1 | Give every chapter a listing and a "Run, expect, break" block. Cut identifier density. Fix the glossary. | Readability is 5 in every batch. |
| P2 | Restructure to 38 chapters, including the two new ones. | It needs the author's decision, because it changes the proposal's fixed outline. |
| P2 | Restructure the companion along the architecture described in this review. | It makes the code teach what the chapters teach. |
| P3 | Run the reader trials already planned in ROADMAP.md on the revised Part I–III. | Measures whether the changes worked. |
