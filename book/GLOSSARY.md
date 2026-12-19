# Glossary

These definitions support the in-context explanations. Follow the chapter link for the motivation, alternatives and ServiceMind walkthrough. The terms describe separate responsibilities even when one implementation combines them.

## Foundations and organisation

| Term | Meaning | Developed in |
| --- | --- | --- |
| Application | Cooperating software that helps someone carry out work | [1](chapters/01-the-architecture-behind-a-simple-request.md) |
| Architecture | Important responsibilities, relationships and decisions that shape an application | [1](chapters/01-the-architecture-behind-a-simple-request.md) |
| Boundary | A point where information, ownership, trust or execution responsibility changes | [1](chapters/01-the-architecture-behind-a-simple-request.md) |
| Tenant | An organisational partition whose records and permissions are separated from others | [1](chapters/01-the-architecture-behind-a-simple-request.md) |
| Business rule | A condition that decides whether terms or an action are acceptable | [1](chapters/01-the-architecture-behind-a-simple-request.md) |
| Policy | The business rules used for one decision. An access policy, such as Requests.Review, decides who may invoke an operation | [1](chapters/01-the-architecture-behind-a-simple-request.md), [2](chapters/02-introducing-servicemind-our-reference-application.md) |
| Use case | An application operation that carries out one intention, such as checking eligibility or recording approval | [1](chapters/01-the-architecture-behind-a-simple-request.md) |
| Quality attribute | A property such as reliability or maintainability evaluated for a stated operation and conditions | [1](chapters/01-the-architecture-behind-a-simple-request.md) |
| Cohesion | How closely responsibilities within a component belong together | [1](chapters/01-the-architecture-behind-a-simple-request.md) |
| Coupling | Dependencies that make components depend on or coordinate with one another | [1](chapters/01-the-architecture-behind-a-simple-request.md) |
| Handler | The code that carries out one application message | [2](chapters/02-introducing-servicemind-our-reference-application.md) |
| Adapter | Code that connects application behaviour to an outer mechanism, such as a database, provider or model runner | [3](chapters/03-choosing-an-architecture-for-a-greenfield-dotnet-application.md) |
| Vertical slice | The code and contracts for carrying out one application intention across its technical responsibilities | [5](chapters/05-understanding-vertical-slice-architecture.md) |
| Port | The application-owned contract an adapter implements | [6](chapters/06-combining-vertical-slices-with-clean-architecture.md) |
| Mechanism | Code that carries out part of the implementation, such as reading a row, in contrast with the policy it serves | [6](chapters/06-combining-vertical-slices-with-clean-architecture.md) |
| Dependency inversion | Directing implementation dependencies towards contracts owned by the policy or application boundary | [6](chapters/06-combining-vertical-slices-with-clean-architecture.md) |
| Clean Architecture | An approach that directs source dependencies towards application and business policy | [6](chapters/06-combining-vertical-slices-with-clean-architecture.md) |
| Module | A named capability with explicit ownership and collaboration boundaries | [7](chapters/07-designing-a-modular-monolith.md) |
| Modular monolith | An application with deliberate internal module boundaries and a common deployment | [7](chapters/07-designing-a-modular-monolith.md) |
| Source generator | A compiler component that produces C# from declarations in the project during the build | [8](chapters/08-building-the-first-complete-feature-with-sinew.md) |
| Entity–relationship diagram | A model of record kinds and their relationships | [9](chapters/09-modelling-business-rules-approvals-and-concurrency.md) |
| Cardinality (data model) | The minimum and maximum related records allowed at a relationship end | [9](chapters/09-modelling-business-rules-approvals-and-concurrency.md) |
| Invariant | A condition the business requires accepted state to preserve | [9](chapters/09-modelling-business-rules-approvals-and-concurrency.md) |
| Transaction | A group of changes with an acceptance and rollback boundary in the selected store | [9](chapters/09-modelling-business-rules-approvals-and-concurrency.md) |
| Input version | The version of source text and context an analysis attempt used | [9](chapters/09-modelling-business-rules-approvals-and-concurrency.md) |
| Review revision | The complete accepted terms presented for a human decision | [9](chapters/09-modelling-business-rules-approvals-and-concurrency.md) |
| Case-state version | An ordering value for accepted changes to the case's published state | [9](chapters/09-modelling-business-rules-approvals-and-concurrency.md) |
| Concurrency | Operations overlapping in time; as a setting, the number allowed to overlap | [9](chapters/09-modelling-business-rules-approvals-and-concurrency.md) |
| Optimistic concurrency | Accepting a write only if the relevant version or condition remains current | [9](chapters/09-modelling-business-rules-approvals-and-concurrency.md) |

## Messaging and workflow

| Term | Meaning | Developed in |
| --- | --- | --- |
| CQS | Command–query separation: a query returns information without changing state, and a command changes state and returns at most a receipt | [5](chapters/05-understanding-vertical-slice-architecture.md) |
| CQRS | Command Query Responsibility Segregation: separate models for changing state and for reading it, which may but need not use separate stores | [5](chapters/05-understanding-vertical-slice-architecture.md) |
| Query | An operation whose purpose is to return information | [10](chapters/10-commands-queries-events-and-their-contracts.md) |
| Command | A request addressed to an owner to perform work | [10](chapters/10-commands-queries-events-and-their-contracts.md) |
| Event | A statement of an established fact owned by its producer | [10](chapters/10-commands-queries-events-and-their-contracts.md) |
| Contract | The agreed shape and meaning of information exchanged across a boundary | [10](chapters/10-commands-queries-events-and-their-contracts.md) |
| Correlation | Grouping related work for investigation | [10](chapters/10-commands-queries-events-and-their-contracts.md) |
| Causation | The relationship to the preceding message or operation that caused another record | [10](chapters/10-commands-queries-events-and-their-contracts.md) |
| Temporal coupling | Requiring participants to be available together for work to progress | [11](chapters/11-moving-from-synchronous-calls-to-asynchronous-messaging.md) |
| At-most-once delivery | A delivery guarantee under which a message arrives once or not at all | [11](chapters/11-moving-from-synchronous-calls-to-asynchronous-messaging.md) |
| At-least-once delivery | A delivery guarantee under which a message may arrive more than once, so each consumer must tolerate repeats | [11](chapters/11-moving-from-synchronous-calls-to-asynchronous-messaging.md) |
| Transactional outbox | Outgoing obligations saved in the transaction that accepts the related business change | [12](chapters/12-reliable-messaging-with-the-transactional-outbox.md) |
| Relay | A component that discovers committed outgoing work and attempts delivery | [12](chapters/12-reliable-messaging-with-the-transactional-outbox.md) |
| Claim (relay) | Temporary ownership of an outgoing row by one relay instance | [12](chapters/12-reliable-messaging-with-the-transactional-outbox.md) |
| Lease | The time limit on a claim, after which another instance may recover the work | [12](chapters/12-reliable-messaging-with-the-transactional-outbox.md) |
| Fencing value | A claim version checked when completing work, so a stale owner's update is rejected | [12](chapters/12-reliable-messaging-with-the-transactional-outbox.md) |
| Inbox | Consumer-scoped evidence that a message's local handling committed | [13](chapters/13-idempotency-inboxes-and-duplicate-delivery.md) |
| Idempotency | Repeating the same intended operation preserves the effect of performing it once | [13](chapters/13-idempotency-inboxes-and-duplicate-delivery.md) |
| Deduplication | Recognising repeated work or delivery through retained identity | [13](chapters/13-idempotency-inboxes-and-duplicate-delivery.md) |
| Projection | A derived view of information owned elsewhere | [14](chapters/14-eventual-consistency-and-distributed-workflows.md) |
| Eventual consistency | Allowing delayed views or owners to converge under defined progress conditions | [14](chapters/14-eventual-consistency-and-distributed-workflows.md) |
| Saga | Coordination of a business process across local transactions, with a policy for partial completion and failure | [15](chapters/15-sagas-compensation-and-long-running-processes.md) |
| Compensation | A new operation intended to counter an earlier effect | [15](chapters/15-sagas-compensation-and-long-running-processes.md) |
| Dead-letter queue | Where a broker keeps deliveries its normal handling could not complete | [29](chapters/29-observability-diagnostics-and-operational-recovery.md) |
| Quarantine | Application-controlled isolation of rejected work, with a reason and a recovery path | [29](chapters/29-observability-diagnostics-and-operational-recovery.md) |

## AI and digital trust

| Term | Meaning | Developed in |
| --- | --- | --- |
| Inference | Running a trained model on supplied input | [16](chapters/16-where-artificial-intelligence-belongs-in-an-application.md) |
| Baseline | A simpler approach evaluated against the same task | [16](chapters/16-where-artificial-intelligence-belongs-in-an-application.md) |
| Held-out set | Evaluation examples kept outside the tuning process for the candidate being tested | [16](chapters/16-where-artificial-intelligence-belongs-in-an-application.md) |
| Abstention | Declining to assert a value when the task cannot be supported | [16](chapters/16-where-artificial-intelligence-belongs-in-an-application.md) |
| Quantisation | Representing some model values with fewer bits, with resource and quality consequences | [17](chapters/17-obtaining-and-validating-structured-model-output.md) |
| Schema validation | Checking representation, fields and types against an explicit contract | [17](chapters/17-obtaining-and-validating-structured-model-output.md) |
| Semantic validation | Checking whether values have the intended supported meaning | [17](chapters/17-obtaining-and-validating-structured-model-output.md) |
| RAG | Supplying selected source material to a model before generation | [18](chapters/18-retrieval-augmented-generation-and-knowledge-boundaries.md) |
| Embedding | A numerical representation used in some similarity-search mechanisms | [18](chapters/18-retrieval-augmented-generation-and-knowledge-boundaries.md) |
| Prompt injection | Supplied content attempting to redirect model behaviour beyond the intended task | [18](chapters/18-retrieval-augmented-generation-and-knowledge-boundaries.md) |
| Tool | An application capability a model may ask the application to run, described by a name, a description and an argument schema | [19](chapters/19-exposing-application-capabilities-as-tools.md) |
| Tool adapter | Code that turns a model's tool request into an application operation under a trusted caller, and returns the result to the model | [19](chapters/19-exposing-application-capabilities-as-tools.md) |
| Model Context Protocol (MCP) | An open protocol through which an assistant in one program discovers and calls tools that another program publishes | [19](chapters/19-exposing-application-capabilities-as-tools.md) |
| Tool annotation | A hint such as `readOnlyHint` attached to a tool. Clients treat it as untrusted, and it enforces nothing | [19](chapters/19-exposing-application-capabilities-as-tools.md) |
| Agent caller | A caller context whose kind is Agent, set by the adapter rather than by tool arguments | [19](chapters/19-exposing-application-capabilities-as-tools.md) |
| Agent | Software that can select a tool or operation in pursuit of a goal | [20](chapters/20-building-an-event-driven-ai-onboarding-agent.md) |
| Authentication | Establishing the accepted identity of a caller | [21](chapters/21-designing-identity-and-authorisation-boundaries.md) |
| Authorisation | Determining which action that caller may perform in the current context | [21](chapters/21-designing-identity-and-authorisation-boundaries.md) |
| Claim (identity) | An assertion about a subject or identity | [21](chapters/21-designing-identity-and-authorisation-boundaries.md) |
| Delegation | Associating an actor with another user's permitted purpose and scope | [22](chapters/22-governing-agent-identity-capabilities-and-human-approval.md) |
| Revocation | Removing permission before its ordinary expiry | [22](chapters/22-governing-agent-identity-capabilities-and-human-approval.md) |
| Selective disclosure | Presenting selected issuer-protected assertions while omitting other selectively issued values | [23](chapters/23-accepting-verifiable-evidence-from-outside-your-boundary.md) |
| Key binding | The SD-JWT mechanism by which the holder proves control of the key the issuer bound to the credential | [23](chapters/23-accepting-verifiable-evidence-from-outside-your-boundary.md) |
| Nonce | A fresh challenge binding a response to an intended interaction | [23](chapters/23-accepting-verifiable-evidence-from-outside-your-boundary.md) |
| Audience | The intended recipient under the verification protocol | [23](chapters/23-accepting-verifiable-evidence-from-outside-your-boundary.md) |

## Operation and performance

| Term | Meaning | Developed in |
| --- | --- | --- |
| Container | A running instance of an image packaging a process and dependencies | [25](chapters/25-building-a-reproducible-local-development-environment.md) |
| Unit test | A test that supplies every collaborator itself and needs no engine, broker or host | [26](chapters/26-testing-the-architecture.md) |
| Integration test | A test that runs code against a real engine, broker or host | [26](chapters/26-testing-the-architecture.md) |
| Test container | A throwaway dependency container that test code starts and removes | [26](chapters/26-testing-the-architecture.md) |
| Fake clock | A `TimeProvider` the test controls, so time-dependent rules can be checked without waiting | [26](chapters/26-testing-the-architecture.md) |
| Contract test | A test that checks the shape a producer emits without starting a consumer | [26](chapters/26-testing-the-architecture.md) |
| Snapshot | A reviewed copy of an output stored beside its test, which fails when the output differs | [26](chapters/26-testing-the-architecture.md) |
| Architectural fitness function | A check that gives an objective verdict on an architectural characteristic, such as a test that fails the build | [26](chapters/26-testing-the-architecture.md) |
| Baseline allowlist | The known violations a rule tolerates. New and vanished entries both fail, so the list only shrinks | [26](chapters/26-testing-the-architecture.md) |
| Fault injection | Making a chosen dependency fail at a chosen point to test a recovery promise | [26](chapters/26-testing-the-architecture.md) |
| Managed identity | A cloud workload identity obtained without embedding a long-lived application secret | [27](chapters/27-mapping-the-reference-architecture-to-azure.md) |
| Infrastructure as code | Versioned declarations or code defining environment resources | [28](chapters/28-infrastructure-as-code-and-deployment-automation.md) |
| Observability | Inferring application behaviour from emitted and retained evidence | [29](chapters/29-observability-diagnostics-and-operational-recovery.md) |
| Cardinality (metrics) | The number of distinct label values a metric records | [29](chapters/29-observability-diagnostics-and-operational-recovery.md) |
| RPO | The acceptable data-loss interval for a defined failure | [30](chapters/30-reliability-security-and-production-readiness.md) |
| RTO | The acceptable time to restore a defined service | [30](chapters/30-reliability-security-and-production-readiness.md) |
| SLI | A measured indicator of a service outcome | [30](chapters/30-reliability-security-and-production-readiness.md) |
| SLO | An agreed target for a scoped service indicator | [30](chapters/30-reliability-security-and-production-readiness.md) |
| Native AOT | Publishing native application code ahead of execution for a particular target | [32](chapters/32-source-generation-sinew-and-native-aot.md) |
| Latency | Time between the stated start and finish of an operation | [33](chapters/33-measuring-application-and-workflow-performance.md) |
| Throughput | Completed work per unit of time at the stated boundary | [33](chapters/33-measuring-application-and-workflow-performance.md) |
| Backpressure | Limiting or deferring intake when downstream capacity is constrained | [34](chapters/34-scaling-event-consumers-and-ai-workloads.md) |
| Watermark | A source position that connects a historical copy with the changes made after it | [35](chapters/35-evolving-the-modular-monolith.md) |
| Microservice | A separately deployed application with bounded capability and data responsibility | [36](chapters/36-when-to-introduce-microservices.md) |

[Reading guide](READING-GUIDE.md) · [Contents](CONTENTS.md)
