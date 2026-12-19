# Glossary

These definitions support the in-context explanations. Follow the chapter link for the motivation, alternatives and ServiceMind walkthrough. The terms describe separate responsibilities even when one implementation combines them.

## Foundations and organisation

| Term | Meaning | Developed in |
| --- | --- | --- |
| Architecture | Important responsibilities, relationships and decisions that shape an application | [1](chapters/01-the-architecture-behind-a-simple-request.md) |
| Case | The saved record of a request, which keeps the original ticket with the terms derived from it | [1](chapters/01-the-architecture-behind-a-simple-request.md) |
| Terms | The details someone can review, such as the type of database and the number of days | [1](chapters/01-the-architecture-behind-a-simple-request.md) |
| Eligibility | Whether the requested terms, and any evidence, satisfy the business policy for the resource | [1](chapters/01-the-architecture-behind-a-simple-request.md), [24](chapters/24-integrating-verifiable-evidence-into-business-workflows.md) |
| Provider | The system that creates and manages a resource, such as the development database | [1](chapters/01-the-architecture-behind-a-simple-request.md) |
| External effect | A change outside ServiceMind's own records, such as creating a database | [1](chapters/01-the-architecture-behind-a-simple-request.md) |
| Boundary | A point where information, ownership, trust or execution responsibility changes | [1](chapters/01-the-architecture-behind-a-simple-request.md) |
| Tenant | An organisational partition whose records and permissions are separated from others | [1](chapters/01-the-architecture-behind-a-simple-request.md) |
| Business rule | A condition that decides whether terms or an action are acceptable | [1](chapters/01-the-architecture-behind-a-simple-request.md) |
| Policy | The business rules used for one decision. An access policy, such as Requests.Review, decides who may invoke an operation | [1](chapters/01-the-architecture-behind-a-simple-request.md), [2](chapters/02-introducing-servicemind-our-reference-application.md) |
| Use case | An application operation that carries out one intention, such as checking eligibility or recording approval | [1](chapters/01-the-architecture-behind-a-simple-request.md) |
| Quality attribute | A property such as reliability or maintainability evaluated for a stated operation and conditions | [1](chapters/01-the-architecture-behind-a-simple-request.md) |
| Cohesion | How closely responsibilities within a component belong together | [1](chapters/01-the-architecture-behind-a-simple-request.md) |
| Coupling | Dependencies that make components depend on or coordinate with one another | [1](chapters/01-the-architecture-behind-a-simple-request.md) |
| Handler | The code that carries out one application message | [2](chapters/02-introducing-servicemind-our-reference-application.md) |
| Caller context | A description of the actor invoking an operation, such as an employee, a manager or software acting for a user | [2](chapters/02-introducing-servicemind-our-reference-application.md) |
| Layered architecture | Grouping code by technical responsibility, such as presentation, application, domain and persistence | [3](chapters/03-choosing-an-architecture-for-a-greenfield-dotnet-application.md), [4](chapters/04-rethinking-traditional-layered-architecture.md) |
| Adapter | Code that connects application behaviour to an outer mechanism, such as a database, provider or model runner | [3](chapters/03-choosing-an-architecture-for-a-greenfield-dotnet-application.md) |
| Container (C4) | In a C4 container diagram, any runtime boundary, such as an application or a data store | [3](chapters/03-choosing-an-architecture-for-a-greenfield-dotnet-application.md) |
| Architecture decision record (ADR) | A record of why a choice was appropriate at a particular time, with enough context for a future developer to reconsider it | [3](chapters/03-choosing-an-architecture-for-a-greenfield-dotnet-application.md) |
| Vertical slice | The code and contracts for carrying out one application intention across its technical responsibilities | [5](chapters/05-understanding-vertical-slice-architecture.md) |
| Port | The application-owned contract an adapter implements | [6](chapters/06-combining-vertical-slices-with-clean-architecture.md) |
| Mechanism | Code that carries out part of the implementation, such as reading a row, in contrast with the policy it serves | [6](chapters/06-combining-vertical-slices-with-clean-architecture.md) |
| Dependency inversion | Directing implementation dependencies towards contracts owned by the policy or application boundary | [6](chapters/06-combining-vertical-slices-with-clean-architecture.md) |
| Clean Architecture | An approach that directs source dependencies towards application and business policy | [3](chapters/03-choosing-an-architecture-for-a-greenfield-dotnet-application.md), [6](chapters/06-combining-vertical-slices-with-clean-architecture.md) |
| Module | A named capability with explicit ownership and collaboration boundaries | [3](chapters/03-choosing-an-architecture-for-a-greenfield-dotnet-application.md), [7](chapters/07-designing-a-modular-monolith.md) |
| Modular monolith | An application with deliberate internal module boundaries and a common deployment | [3](chapters/03-choosing-an-architecture-for-a-greenfield-dotnet-application.md), [7](chapters/07-designing-a-modular-monolith.md) |
| Entry adapter | An adapter that translates an incoming interaction, such as an HTTP request or a tool call, into the application's caller context and message | [8](chapters/08-building-the-first-complete-feature-with-sinew.md), [21](chapters/21-designing-identity-and-authorisation-boundaries.md) |
| Source generator | A compiler component that produces C# from declarations in the project during the build | [8](chapters/08-building-the-first-complete-feature-with-sinew.md) |
| Entity–relationship diagram | A model of record kinds and their relationships | [9](chapters/09-modelling-business-rules-approvals-and-concurrency.md) |
| Cardinality (data model) | The minimum and maximum related records allowed at a relationship end | [9](chapters/09-modelling-business-rules-approvals-and-concurrency.md) |
| Invariant | A condition the business requires accepted state to preserve | [6](chapters/06-combining-vertical-slices-with-clean-architecture.md), [9](chapters/09-modelling-business-rules-approvals-and-concurrency.md) |
| Transaction | A group of changes with an acceptance and rollback boundary in the selected store | [1](chapters/01-the-architecture-behind-a-simple-request.md), [9](chapters/09-modelling-business-rules-approvals-and-concurrency.md) |
| Input version | The version of source text and context an analysis attempt used | [9](chapters/09-modelling-business-rules-approvals-and-concurrency.md) |
| Review revision | The complete accepted terms presented for a human decision | [1](chapters/01-the-architecture-behind-a-simple-request.md), [9](chapters/09-modelling-business-rules-approvals-and-concurrency.md) |
| Case-state version | An ordering value for accepted changes to the case's published state | [9](chapters/09-modelling-business-rules-approvals-and-concurrency.md) |
| Concurrency | Operations overlapping in time; as a setting, the number allowed to overlap | [9](chapters/09-modelling-business-rules-approvals-and-concurrency.md) |
| Optimistic concurrency | Accepting a write only if the relevant version or condition remains current | [4](chapters/04-rethinking-traditional-layered-architecture.md), [9](chapters/09-modelling-business-rules-approvals-and-concurrency.md) |

## Messaging and workflow

| Term | Meaning | Developed in |
| --- | --- | --- |
| CQS | Command–query separation: a query returns information without changing state, and a command changes state and returns at most a receipt or identifier | [5](chapters/05-understanding-vertical-slice-architecture.md) |
| CQRS | Command Query Responsibility Segregation: separate models for changing state and for reading it, which may but need not use separate stores | [5](chapters/05-understanding-vertical-slice-architecture.md) |
| Contract | What a caller or consumer may rely on: the agreed shape, meaning and outcomes of information exchanged across a boundary | [5](chapters/05-understanding-vertical-slice-architecture.md), [10](chapters/10-commands-queries-events-and-their-contracts.md) |
| Event sourcing | Making an event history the authoritative source of business state | [5](chapters/05-understanding-vertical-slice-architecture.md) |
| Query | An operation whose purpose is to return information | [2](chapters/02-introducing-servicemind-our-reference-application.md), [10](chapters/10-commands-queries-events-and-their-contracts.md) |
| Command | A request addressed to an owner to perform work | [3](chapters/03-choosing-an-architecture-for-a-greenfield-dotnet-application.md), [10](chapters/10-commands-queries-events-and-their-contracts.md) |
| Event | A statement of an established fact owned by its producer | [3](chapters/03-choosing-an-architecture-for-a-greenfield-dotnet-application.md), [10](chapters/10-commands-queries-events-and-their-contracts.md) |
| Event-driven architecture | A style in which producers publish facts and consumers react independently, each owning its reaction | [10](chapters/10-commands-queries-events-and-their-contracts.md) |
| Queue | A destination that holds each message until one worker takes it, so workers that share it divide its work | [10](chapters/10-commands-queries-events-and-their-contracts.md) |
| Subscription | A delivery path that gives one owner its own copy of every message published to it | [10](chapters/10-commands-queries-events-and-their-contracts.md) |
| Retained stream | A stream that keeps messages for a defined period, so consumers can read them again from a recorded position | [10](chapters/10-commands-queries-events-and-their-contracts.md) |
| Integration event | An event that crosses an ownership and release boundary, so it needs a stable wire name and chosen fields | [10](chapters/10-commands-queries-events-and-their-contracts.md) |
| Event contract | The identity, shape and meaning a producer promises the consumers of a fact | [10](chapters/10-commands-queries-events-and-their-contracts.md) |
| Wire format | The representation of a message as transmitted | [10](chapters/10-commands-queries-events-and-their-contracts.md) |
| Payload | The part of a message that carries the fact itself | [10](chapters/10-commands-queries-events-and-their-contracts.md) |
| Envelope | The part of a message that carries what delivery needs, such as the message identifier, tenant, contract name and version | [10](chapters/10-commands-queries-events-and-their-contracts.md) |
| Message identifier | An identifier that survives redelivery, so a retried message keeps its identity and a new decision produces a new message | [10](chapters/10-commands-queries-events-and-their-contracts.md) |
| Correlation identifier | An identifier that groups related work for investigation | [10](chapters/10-commands-queries-events-and-their-contracts.md) |
| Causation identifier | The identifier of the record that directly caused another | [10](chapters/10-commands-queries-events-and-their-contracts.md) |
| Semantic change | A change to what a value means while its type stays the same | [10](chapters/10-commands-queries-events-and-their-contracts.md) |
| Synchronous interaction | An interaction that keeps the caller waiting for the result of an operation | [11](chapters/11-moving-from-synchronous-calls-to-asynchronous-messaging.md) |
| Deferred interaction | An interaction that hands off work whose result is reported later | [11](chapters/11-moving-from-synchronous-calls-to-asynchronous-messaging.md) |
| Handoff | A record transferring responsibility for unfinished work | [11](chapters/11-moving-from-synchronous-calls-to-asynchronous-messaging.md) |
| Temporal coupling | Requiring participants to be available together for work to progress | [11](chapters/11-moving-from-synchronous-calls-to-asynchronous-messaging.md) |
| Status resource | An address the caller can read to inspect later progress | [11](chapters/11-moving-from-synchronous-calls-to-asynchronous-messaging.md) |
| Idempotency key | An identifier for one intended client operation within a defined scope | [11](chapters/11-moving-from-synchronous-calls-to-asynchronous-messaging.md) |
| Approval receipt | The stored committed result of an approval request, bound to its tenant, caller, operation and idempotency key | [11](chapters/11-moving-from-synchronous-calls-to-asynchronous-messaging.md) |
| Fingerprint | A stable representation of the validated input, retained with an approval receipt | [11](chapters/11-moving-from-synchronous-calls-to-asynchronous-messaging.md) |
| At-most-once delivery | A delivery guarantee under which a message arrives once or not at all | [11](chapters/11-moving-from-synchronous-calls-to-asynchronous-messaging.md) |
| At-least-once delivery | A delivery guarantee under which a message may arrive more than once, so each consumer must tolerate repeats | [11](chapters/11-moving-from-synchronous-calls-to-asynchronous-messaging.md) |
| Transactional outbox | Outgoing obligations saved in the transaction that accepts the related business change | [3](chapters/03-choosing-an-architecture-for-a-greenfield-dotnet-application.md), [12](chapters/12-reliable-messaging-with-the-transactional-outbox.md) |
| Relay | A component that discovers committed outgoing work and attempts delivery | [12](chapters/12-reliable-messaging-with-the-transactional-outbox.md) |
| Broker acceptance | The transport's confirmation that it accepted a send under its configured contract. It does not show that a consumer committed its effect | [12](chapters/12-reliable-messaging-with-the-transactional-outbox.md) |
| Claim (relay) | Temporary ownership of an outgoing row by one relay instance | [12](chapters/12-reliable-messaging-with-the-transactional-outbox.md) |
| Lease | The time limit on a claim, after which another instance may recover the work | [12](chapters/12-reliable-messaging-with-the-transactional-outbox.md) |
| Fencing value | A claim version checked when completing work, so a stale owner's update is rejected | [12](chapters/12-reliable-messaging-with-the-transactional-outbox.md) |
| Acknowledgement | A consumer's signal to the delivery service that it finished handling a delivery | [13](chapters/13-idempotency-inboxes-and-duplicate-delivery.md) |
| Inbox | Consumer-scoped evidence that a message's local handling committed | [13](chapters/13-idempotency-inboxes-and-duplicate-delivery.md) |
| Idempotency | Repeating the same intended operation preserves the effect of performing it once | [13](chapters/13-idempotency-inboxes-and-duplicate-delivery.md) |
| Deduplication | Recognising repeated work or delivery through retained identity | [13](chapters/13-idempotency-inboxes-and-duplicate-delivery.md) |
| Projection | A view derived from information owned elsewhere and built for a particular read, such as an activity list | [14](chapters/14-eventual-consistency-and-distributed-workflows.md) |
| Eventual consistency | Allowing delayed views or owners to converge under defined progress conditions | [14](chapters/14-eventual-consistency-and-distributed-workflows.md) |
| Distributed workflow | Work that crosses independent execution and failure boundaries, even when participants share a host | [14](chapters/14-eventual-consistency-and-distributed-workflows.md) |
| Read-your-writes consistency | A caller's subsequent read reflects their own successful change within the promised scope | [14](chapters/14-eventual-consistency-and-distributed-workflows.md) |
| Change message | A message that describes a transition rather than a complete selected state, so applying it needs the correct prior state | [14](chapters/14-eventual-consistency-and-distributed-workflows.md) |
| Backfill | Supplying data from before the current processing path | [14](chapters/14-eventual-consistency-and-distributed-workflows.md) |
| Checkpoint | A record of progress through a source that provides a position, advanced in the same transaction as the effect | [14](chapters/14-eventual-consistency-and-distributed-workflows.md) |
| Saga | Coordination of a business process across local transactions, with a policy for partial completion and failure | [15](chapters/15-sagas-compensation-and-long-running-processes.md) |
| Compensation | A new operation intended to counter an earlier effect | [15](chapters/15-sagas-compensation-and-long-running-processes.md) |
| State machine | The states of an operation and the transitions permitted between them | [15](chapters/15-sagas-compensation-and-long-running-processes.md) |
| Orchestration | Coordination in which one coordinator decides the next commands from stored progress | [15](chapters/15-sagas-compensation-and-long-running-processes.md) |
| Choreography | Coordination in which participants react to one another's events without a central controller | [15](chapters/15-sagas-compensation-and-long-running-processes.md) |
| Deadline | The instant at which a process's waiting policy changes | [15](chapters/15-sagas-compensation-and-long-running-processes.md) |
| Dead-letter queue | Where a broker keeps deliveries its normal handling could not complete | [29](chapters/29-observability-diagnostics-and-operational-recovery.md) |
| Quarantine | Application-controlled isolation of rejected work, with a reason and a recovery path | [29](chapters/29-observability-diagnostics-and-operational-recovery.md) |

## AI and digital trust

| Term | Meaning | Developed in |
| --- | --- | --- |
| Inference | Running a trained model on supplied input | [16](chapters/16-where-artificial-intelligence-belongs-in-an-application.md) |
| Baseline | A simpler approach or starting implementation measured against the same task | [16](chapters/16-where-artificial-intelligence-belongs-in-an-application.md), [31](chapters/31-understanding-the-cost-of-application-architecture.md) |
| Held-out set | Evaluation examples kept outside the tuning process for the candidate being tested | [16](chapters/16-where-artificial-intelligence-belongs-in-an-application.md) |
| Abstention | Declining to assert a value when the task cannot be supported | [16](chapters/16-where-artificial-intelligence-belongs-in-an-application.md) |
| Structured extraction | Turning text into typed fields | [17](chapters/17-obtaining-and-validating-structured-model-output.md) |
| Validation | Checking extracted fields against a contract and the application's rules | [17](chapters/17-obtaining-and-validating-structured-model-output.md) |
| Deterministic decision | A decision that gives the same answer from the same trusted facts and policy version | [17](chapters/17-obtaining-and-validating-structured-model-output.md) |
| Quantisation | Representing some model values with fewer bits, with resource and quality consequences | [17](chapters/17-obtaining-and-validating-structured-model-output.md) |
| RAG | Supplying selected source material to a model before generation | [18](chapters/18-retrieval-augmented-generation-and-knowledge-boundaries.md) |
| Embedding | A numerical representation used in some similarity-search mechanisms | [18](chapters/18-retrieval-augmented-generation-and-knowledge-boundaries.md) |
| Prompt injection | Supplied content attempting to redirect model behaviour beyond the intended task | [18](chapters/18-retrieval-augmented-generation-and-knowledge-boundaries.md) |
| Tool | An application capability a model may ask the application to run, described by a name, a description and an argument schema | [19](chapters/19-exposing-application-capabilities-as-tools.md) |
| Tool adapter | Code that turns a model's tool request into an application operation under a trusted caller, and returns the result to the model | [19](chapters/19-exposing-application-capabilities-as-tools.md) |
| Model Context Protocol (MCP) | An open protocol through which an assistant in one program discovers and calls tools that another program publishes | [19](chapters/19-exposing-application-capabilities-as-tools.md) |
| Tool annotation | A hint, such as `readOnlyHint`, that a server attaches to an MCP tool. Clients treat it as untrusted unless they trust the server, and it enforces nothing | [19](chapters/19-exposing-application-capabilities-as-tools.md) |
| Agent caller | A caller context whose kind is Agent, set by the adapter rather than by tool arguments | [19](chapters/19-exposing-application-capabilities-as-tools.md) |
| Agent | Software that can select a tool or operation in pursuit of a goal | [20](chapters/20-building-an-event-driven-ai-onboarding-agent.md) |
| Plan | A record of the accepted tasks and their parameters, such as an onboarding plan | [20](chapters/20-building-an-event-driven-ai-onboarding-agent.md) |
| Coordinator | The component that decides which approved tasks may start and tracks their outcomes | [20](chapters/20-building-an-event-driven-ai-onboarding-agent.md) |
| Dependency graph | A description of which task needs which prior condition | [20](chapters/20-building-an-event-driven-ai-onboarding-agent.md) |
| Scheduled message | A retained instruction with a due time, such as a reminder or an expiry check | [20](chapters/20-building-an-event-driven-ai-onboarding-agent.md) |
| Stream query | An in-process query whose results are enumerated over time | [20](chapters/20-building-an-event-driven-ai-onboarding-agent.md) |
| Run budget | A limit on the conversational work an agent may perform | [20](chapters/20-building-an-event-driven-ai-onboarding-agent.md) |
| Authentication | Establishing the accepted identity of a caller | [21](chapters/21-designing-identity-and-authorisation-boundaries.md) |
| Authorisation | Determining which action that caller may perform in the current context | [21](chapters/21-designing-identity-and-authorisation-boundaries.md) |
| Claim (identity) | An assertion about a subject or identity | [21](chapters/21-designing-identity-and-authorisation-boundaries.md) |
| Trust | A decision to accept an assertion for a specified purpose | [21](chapters/21-designing-identity-and-authorisation-boundaries.md) |
| Principal | The authenticated actor and its relevant verified claims | [21](chapters/21-designing-identity-and-authorisation-boundaries.md) |
| Credential | Evidence used to establish an identity or another assertion | [21](chapters/21-designing-identity-and-authorisation-boundaries.md) |
| Delegation | Associating an actor with another user's permitted purpose and scope | [22](chapters/22-governing-agent-identity-capabilities-and-human-approval.md) |
| Grant | Permission for an action over a scope under stated conditions | [22](chapters/22-governing-agent-identity-capabilities-and-human-approval.md) |
| Revocation | Removing permission before its ordinary expiry | [22](chapters/22-governing-agent-identity-capabilities-and-human-approval.md) |
| JWT | JSON Web Token: a compact representation of claims; the issuer's signature protects their integrity, but anyone who receives the token can read them | [23](chapters/23-accepting-verifiable-evidence-from-outside-your-boundary.md) |
| Selective disclosure | Presenting chosen issuer-signed claims while withholding the rest | [23](chapters/23-accepting-verifiable-evidence-from-outside-your-boundary.md) |
| SD-JWT | Selective Disclosure JWT: a format that places selected claim values in separate disclosures, whose digests the issuer signs | [23](chapters/23-accepting-verifiable-evidence-from-outside-your-boundary.md) |
| Disclosure | In SD-JWT, a separate piece that carries one selectively disclosable claim value | [23](chapters/23-accepting-verifiable-evidence-from-outside-your-boundary.md) |
| Digest | A hash of a disclosure; the issuer signs the digests, and the verifier recomputes them from the disclosures it receives | [23](chapters/23-accepting-verifiable-evidence-from-outside-your-boundary.md) |
| Salt | A random value in each disclosure, so a verifier cannot recover a withheld value by hashing its few possible values | [23](chapters/23-accepting-verifiable-evidence-from-outside-your-boundary.md) |
| Issuer | The party that signs an assertion, such as a training record | [23](chapters/23-accepting-verifiable-evidence-from-outside-your-boundary.md) |
| Holder | The party that receives an issued credential and controls what it presents | [23](chapters/23-accepting-verifiable-evidence-from-outside-your-boundary.md) |
| Verifier | The party that evaluates a presentation for its own decision | [23](chapters/23-accepting-verifiable-evidence-from-outside-your-boundary.md) |
| Presentation | The holder's selected material for one verifier interaction | [23](chapters/23-accepting-verifiable-evidence-from-outside-your-boundary.md) |
| Key binding | The SD-JWT mechanism by which the holder proves control of the key the issuer bound to the credential | [23](chapters/23-accepting-verifiable-evidence-from-outside-your-boundary.md) |
| Holder proof | The short key-binding JWT the holder signs over a presentation | [23](chapters/23-accepting-verifiable-evidence-from-outside-your-boundary.md) |
| Challenge (nonce) | The fresh value a verifier expects back for one interaction | [23](chapters/23-accepting-verifiable-evidence-from-outside-your-boundary.md) |
| Audience | The value that identifies the intended verifier | [23](chapters/23-accepting-verifiable-evidence-from-outside-your-boundary.md) |
| Replay | Repeating a previously received presentation | [23](chapters/23-accepting-verifiable-evidence-from-outside-your-boundary.md) |
| Clock skew | Disagreement between clocks, which needs a tolerance separate from the business expiry rule | [24](chapters/24-integrating-verifiable-evidence-into-business-workflows.md) |
| Evidence validity | Whether an assertion holds, given its time and status conditions | [24](chapters/24-integrating-verifiable-evidence-into-business-workflows.md) |
| Execution authority | Whether an external effect may proceed now | [24](chapters/24-integrating-verifiable-evidence-into-business-workflows.md) |

## Operation and performance

| Term | Meaning | Developed in |
| --- | --- | --- |
| Container image | A package of a process and its dependencies from which containers start | [25](chapters/25-building-a-reproducible-local-development-environment.md) |
| Container (runtime) | A running instance of a container image | [25](chapters/25-building-a-reproducible-local-development-environment.md) |
| Volume | Storage that retains data independently of a container's lifetime | [25](chapters/25-building-a-reproducible-local-development-environment.md) |
| Docker Compose | A tool that reads one configuration file to run a set of related containers | [25](chapters/25-building-a-reproducible-local-development-environment.md) |
| Unit test | A test that supplies every collaborator itself and needs no engine, broker or host | [26](chapters/26-testing-the-architecture.md) |
| Integration test | A test that runs code against a real engine, broker or host | [26](chapters/26-testing-the-architecture.md) |
| Test container | A throwaway dependency container that test code starts and removes | [26](chapters/26-testing-the-architecture.md) |
| Fake clock | A `TimeProvider` the test controls, so time-dependent rules can be checked without waiting | [26](chapters/26-testing-the-architecture.md) |
| Contract test | A test that checks the shape a producer emits without starting a consumer | [26](chapters/26-testing-the-architecture.md) |
| Snapshot (test) | A reviewed copy of an output stored beside its test, which fails when the output differs | [26](chapters/26-testing-the-architecture.md) |
| Architectural fitness function | A check that gives an objective verdict on an architectural characteristic, such as a test that fails the build | [26](chapters/26-testing-the-architecture.md) |
| Baseline allowlist | The known violations a rule tolerates. New and vanished entries both fail, so the list only shrinks | [26](chapters/26-testing-the-architecture.md) |
| Fault injection | Making a chosen dependency fail at a chosen point to test a recovery promise | [26](chapters/26-testing-the-architecture.md) |
| Managed identity | A cloud workload identity obtained without embedding a long-lived application secret | [27](chapters/27-mapping-the-reference-architecture-to-azure.md) |
| Replica | A running instance of an application revision | [27](chapters/27-mapping-the-reference-architecture-to-azure.md) |
| Topic | A Service Bus entity that sends each published message to every configured subscription, each with its own retained delivery path | [27](chapters/27-mapping-the-reference-architecture-to-azure.md) |
| Control-plane and data-plane operations | A control-plane operation creates or configures resources; a data-plane operation uses them, such as sending a message | [27](chapters/27-mapping-the-reference-architecture-to-azure.md) |
| Role assignment | The link between an identity, its permitted operations and a resource scope | [27](chapters/27-mapping-the-reference-architecture-to-azure.md) |
| Infrastructure as code | Versioned declarations or code defining environment resources | [28](chapters/28-infrastructure-as-code-and-deployment-automation.md) |
| Federation (OIDC) | Authenticating a pipeline with a short-lived OpenID Connect token from an accepted identity relationship, instead of a stored long-lived client secret | [28](chapters/28-infrastructure-as-code-and-deployment-automation.md) |
| Expand-and-contract migration | A migration that introduces a compatible representation, moves readers and writers, then removes the obsolete structure | [28](chapters/28-infrastructure-as-code-and-deployment-automation.md) |
| Release manifest | A record that associates image digests, infrastructure revision, schema version, supported message contracts and configuration shape for one release | [28](chapters/28-infrastructure-as-code-and-deployment-automation.md) |
| Observability | Inferring application behaviour from emitted and retained evidence | [29](chapters/29-observability-diagnostics-and-operational-recovery.md) |
| Log | A record of an event with its context | [29](chapters/29-observability-diagnostics-and-operational-recovery.md) |
| Metric | A measurement of an aggregated quantity over time | [29](chapters/29-observability-diagnostics-and-operational-recovery.md) |
| Span and trace | A span describes one bounded execution; a trace connects related spans | [29](chapters/29-observability-diagnostics-and-operational-recovery.md) |
| Cardinality (metrics) | The number of distinct label values a metric records | [29](chapters/29-observability-diagnostics-and-operational-recovery.md) |
| Runbook | The written procedure an operator follows for a known kind of incident | [29](chapters/29-observability-diagnostics-and-operational-recovery.md) |
| Production readiness | A judgement about a workload's agreed behaviour and operating arrangements | [30](chapters/30-reliability-security-and-production-readiness.md) |
| Reliability | Whether intended outcomes hold under the relevant conditions | [30](chapters/30-reliability-security-and-production-readiness.md) |
| Failure domain | A set of components that can fail together | [30](chapters/30-reliability-security-and-production-readiness.md) |
| Threat model | A description of assets, actors, boundaries and plausible ways those boundaries can be crossed | [30](chapters/30-reliability-security-and-production-readiness.md) |
| RPO | The acceptable data-loss interval for a defined failure | [30](chapters/30-reliability-security-and-production-readiness.md) |
| RTO | The acceptable time to restore a defined service | [30](chapters/30-reliability-security-and-production-readiness.md) |
| SLI | A measured indicator of a service outcome | [30](chapters/30-reliability-security-and-production-readiness.md) |
| SLO | An agreed target for a scoped service indicator | [30](chapters/30-reliability-security-and-production-readiness.md) |
| Performance engineering | Measuring the cost of satisfying requirements | [31](chapters/31-understanding-the-cost-of-application-architecture.md) |
| Microbenchmark | A benchmark that isolates a small operation | [31](chapters/31-understanding-the-cost-of-application-architecture.md) |
| End-to-end benchmark | A benchmark that measures a wider path with its actual boundaries | [31](chapters/31-understanding-the-cost-of-application-architecture.md) |
| Setup | Work performed before timing starts, such as building inputs or resolving services | [31](chapters/31-understanding-the-cost-of-application-architecture.md) |
| Managed allocation | Creating managed objects or buffers, reported per call as allocated bytes | [31](chapters/31-understanding-the-cost-of-application-architecture.md) |
| Garbage collection | Reclaiming managed objects that are no longer reachable | [31](chapters/31-understanding-the-cost-of-application-architecture.md) |
| Distribution | The variation in a set of observations, described by its count, spread and percentiles | [31](chapters/31-understanding-the-cost-of-application-architecture.md) |
| Warmup | Untimed invocations run before the comparison samples are collected | [31](chapters/31-understanding-the-cost-of-application-architecture.md) |
| Percentile | A boundary within ordered observations. The 95th percentile, or p95, is the value at or below which about 95% of observations fall | [31](chapters/31-understanding-the-cost-of-application-architecture.md) |
| Compilation | Translating source into executable forms | [32](chapters/32-source-generation-sinew-and-native-aot.md) |
| JIT | Just-in-time compilation: producing native machine code during execution | [32](chapters/32-source-generation-sinew-and-native-aot.md) |
| AOT | Ahead-of-time compilation: producing native code before execution | [32](chapters/32-source-generation-sinew-and-native-aot.md) |
| Native AOT | Publishing native application code ahead of execution for a particular target | [32](chapters/32-source-generation-sinew-and-native-aot.md) |
| Reflection | Inspecting types and members at runtime | [32](chapters/32-source-generation-sinew-and-native-aot.md) |
| Trimming | Removing code the publisher determines is unnecessary | [32](chapters/32-source-generation-sinew-and-native-aot.md) |
| ReadyToRun | Storing precompiled native code inside ordinary assemblies while keeping the JIT for the rest | [32](chapters/32-source-generation-sinew-and-native-aot.md) |
| Measurement boundary | The points at which timing starts and ends | [33](chapters/33-measuring-application-and-workflow-performance.md) |
| Latency | Time between the stated start and finish of an operation | [1](chapters/01-the-architecture-behind-a-simple-request.md), [33](chapters/33-measuring-application-and-workflow-performance.md) |
| Throughput | Completed work per unit of time at the stated boundary | [1](chapters/01-the-architecture-behind-a-simple-request.md), [33](chapters/33-measuring-application-and-workflow-performance.md) |
| Offered load | The attempted arrivals a workload presents | [33](chapters/33-measuring-application-and-workflow-performance.md) |
| Closed-loop client | A client that waits for a response before sending more work, so its arrivals fall when responses slow | [33](chapters/33-measuring-application-and-workflow-performance.md) |
| Arrival-rate workload | A workload that attempts requests according to a schedule, whatever the responses | [33](chapters/33-measuring-application-and-workflow-performance.md) |
| Median | The middle ordered observation | [33](chapters/33-measuring-application-and-workflow-performance.md) |
| Parallelism | Simultaneous execution using separate processing resources | [34](chapters/34-scaling-event-consumers-and-ai-workloads.md) |
| Competing consumer | One of several workers receiving work for the same logical recipient | [34](chapters/34-scaling-event-consumers-and-ai-workloads.md) |
| Independent subscriber | A consumer that receives its own copy of a fact | [34](chapters/34-scaling-event-consumers-and-ai-workloads.md) |
| Backpressure | Limiting or deferring intake when downstream capacity is constrained | [34](chapters/34-scaling-event-consumers-and-ai-workloads.md) |
| Prefetch | Receiving deliveries ahead of available handlers | [34](chapters/34-scaling-event-consumers-and-ai-workloads.md) |
| Per-key ordering | Serialising related work for one key while other keys proceed | [34](chapters/34-scaling-event-consumers-and-ai-workloads.md) |

## Evolution

| Term | Meaning | Developed in |
| --- | --- | --- |
| Architectural evolution | Changing ownership, process and data arrangements in response to evidence | [35](chapters/35-evolving-the-modular-monolith.md) |
| Architectural migration | The controlled movement from one working arrangement to another, with an end condition, an account of overlapping versions and a recovery route | [35](chapters/35-evolving-the-modular-monolith.md) |
| Watermark | A source position that connects a historical copy with the changes made after it | [35](chapters/35-evolving-the-modular-monolith.md) |
| Microservice | A separately deployed application with bounded capability and data responsibility | [3](chapters/03-choosing-an-architecture-for-a-greenfield-dotnet-application.md), [36](chapters/36-when-to-introduce-microservices.md) |
| Bounded context | The scope within which a model's terms have consistent meaning | [36](chapters/36-when-to-introduce-microservices.md) |
| Distributed monolith | Separate processes that still require coordinated releases and share internal assumptions | [36](chapters/36-when-to-introduce-microservices.md) |
| Compatibility window | The set of producer, consumer and retained-data versions that may coexist | [36](chapters/36-when-to-introduce-microservices.md) |
| Attribution | The link from an external effect to the operation that created it | [38](chapters/38-architectural-lessons-and-future-evolution.md) |
| Desired state | The state the current business decision requires | [38](chapters/38-architectural-lessons-and-future-evolution.md) |
| Observed state | What the application last established about an external system | [38](chapters/38-architectural-lessons-and-future-evolution.md) |
| Cleanup | An outstanding action needed to reconcile desired and observed state, such as a release the application still owes | [15](chapters/15-sagas-compensation-and-long-running-processes.md), [38](chapters/38-architectural-lessons-and-future-evolution.md) |

[Reading guide](READING-GUIDE.md) · [Contents](CONTENTS.md)
