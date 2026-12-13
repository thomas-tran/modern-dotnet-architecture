# Annotated contents

The [publication plan](PLAN.md) describes how each chapter moves from draft to verified manuscript. The 32 working chapters include three expanded exemplars. A verified companion exercise can exist before a chapter completes editorial review.

[Read the introduction](INTRODUCTION.md) for the running example, prerequisites and reading paths.

## Part I · Foundations of modern application architecture

Follow the request from a claim in a ticket to a greenfield deployment decision. Chapter 1 establishes what each user-visible status promises. Chapter 2 turns architectural forces into testable ownership decisions. Chapter 3 introduces ServiceMind and opens the running eligibility slice. Chapter 4 chooses the local deployment and walks through a reason to extract a worker. The closing procurement exercise asks readers to transfer the design to another domain.

| Chapter | Explanation and figure | Exercise or evidence |
| --- | --- | --- |
| 1. [The architecture behind a simple request](chapters/01-the-architecture-behind-a-simple-request.md) | Trace the ticket from proposal through approval to provider outcome. | Identify the evidence behind each status on the screen. |
| 2. [Understanding the forces that shape software architecture](chapters/02-understanding-the-forces-that-shape-software-architecture.md) | Translate availability, confidentiality and changeability into observable scenarios. | Assign write ownership and trace a support view that falls behind. |
| 3. [Introducing ServiceMind, our reference application](chapters/03-introducing-servicemind-our-reference-application.md) | Tour the application and follow a query through the browser, HTTP adapter, Sinew and catalogue policy. | Run the eligibility lab as three callers and explain both denials. |
| 4. [Choosing an architecture for a greenfield .NET application](chapters/04-choosing-an-architecture-for-a-greenfield-dotnet-application.md) | Compare three greenfield starting points and choose deployment boundaries. | Walk through worker extraction and transfer the decision to procurement. |

## Part II · Make approval a business decision

A form now saves a request. The approval rule must hold when a user changes the request or a manager uses an older page.

| Chapter | Explanation and figure | Exercise or evidence |
| --- | --- | --- |
| 5. [Understanding vertical slice architecture](chapters/05-submit-request.md) | Trace the running eligibility query and design a durable submission with a scoped retry receipt. | Run the actor and duration cases, then trace a lost submission response. |
| 6. [Read across a tenant boundary safely](chapters/06-tenant-safe-reads.md) | Explain projections and why a resource check must use trusted tenant context. Diagram the query filter. | Attempt to read a request from a different tenant. |
| 7. [Combining vertical slices with Clean Architecture](chapters/07-approval-policy.md) | Compare a direct read with a write use case whose rules stay in plain C#. Show compile-time dependencies. | Run the standalone C# decision table and follow a conditional write that loses a race. |
| 8. [Approve the revision you reviewed](chapters/08-approval-revisions.md) | Explain optimistic concurrency, stale decisions and cancellation. Use a revision timeline. | Attempt approval on revision 1 after revision 2 is committed. |

## Part III · Carry the decision across a failure

Approval has to survive a process restart and trigger work with an independent owner. Readers trace the same request through persistence, delivery and compensation.

| Chapter | Explanation and figure | Exercise or evidence |
| --- | --- | --- |
| 9. [Ask for work or publish a fact](chapters/09-commands-and-facts.md) | Explain commands, internal events and integration events. Identify owners and consumers on a message map. | Decide who should consume `RequestApproved` and who should receive `FulfilRequest`. |
| 10. [From a business decision to reliable event-driven processing](chapters/10-approve-during-broker-outage.md) | Explain the dual-write failure, transaction ownership and the relay. Draw the commit and delayed send. | Run the SQLite rollback and inbox experiment. Rehearse the proposed two-subscriber RabbitMQ recovery drill. |
| 11. [Receive the same message twice](chapters/11-duplicate-deliveries.md) | Distinguish client receipts, the consumer inbox and provider operation IDs. Show where each identifier is checked. | Replay one message and prove one local job commits. |
| 12. [Recover a late provider reply](chapters/12-late-provider-reply.md) | Compare a guarded state transition with a persisted saga. Diagram cancellation, late success and targeted cleanup. | Cancel while provisioning and verify the delayed reply cannot activate access. |

## Part IV · Let AI propose a plan

Start with a small catalogue and a reproducible fixture. Add local inference only after the application can explain and validate a suggestion.

| Chapter | Explanation and figure | Exercise or evidence |
| --- | --- | --- |
| 13. [Establish a baseline](chapters/13-rules-baseline.md) | Explain deterministic rules, ambiguous input and manual triage. Diagram the validation boundary. | Build a held-out ticket set and record the rules baseline. |
| 14. [Evaluate a small local model](chapters/14-evaluate-local-model.md) | Explain structured extraction, abstention, latency and memory. Draw the adapter and evaluation paths. | Compare small Ollama models using the same prompts, data and machine. |
| 15. [Retrieve only permitted knowledge](chapters/15-permitted-retrieval.md) | Explain document retrieval, source attribution and treating retrieved text as input. Draw the tenant filter before retrieval. | Use conflicting synthetic documents and verify no cross-tenant retrieval. |
| 16. [Give an agent a narrow capability](chapters/16-bounded-agent-capabilities.md) | Distinguish an agent identity, an owner and a tool. Draw the trusted entry adapter and Sinew resource policy. | Permit one ticket read, deny approval, revoke access and retry. |

## Part V · Prove a qualification without sending a certificate

An external contractor enters the same request process. The chapters introduce SD-JWT when the evidence crosses an organisation boundary.

| Chapter | Explanation and figure | Exercise or evidence |
| --- | --- | --- |
| 17. [Decide whether a credential helps](chapters/17-directory-or-credential.md) | Compare a first-party directory check with external evidence. Draw the issuer and verifier trust boundaries. | Explain when a directory lookup is sufficient. |
| 18. [Show only the required claims](chapters/18-selective-disclosure.md) | Explain holder-selected disclosures and always-visible metadata. Draw the issuer–holder–verifier flow. | Present training status and inspect what the verifier receives. |
| 19. [Bind evidence to the right request](chapters/19-bind-credential-evidence.md) | Explain holder binding, issuer trust, nonce, audience, account binding and expiry. Draw the challenge exchange. | Present to the wrong account or replay a consumed challenge. |
| 20. [Recheck before fulfilment](chapters/20-evidence-before-fulfilment.md) | Distinguish evidence validity from current policy and approval. Draw the decision timeline. | Expire evidence after approval and verify fulfilment stops. |

## Part VI · Move the same workflow to Azure

The cloud chapters change the operational environment and repeat the original tests. Results describe the tested sandbox.

| Chapter | Explanation and figure | Exercise or evidence |
| --- | --- | --- |
| 21. [Separate the web and worker hosts](chapters/21-web-and-worker-hosts.md) | Explain process boundaries, broker differences and relay wake-up. Draw local and Azure deployment views. | Decide which processes must stay active during a broker outage. |
| 22. [Deploy with infrastructure as code](chapters/22-infrastructure-as-code.md) | Explain identity, network boundaries, settings and teardown in a disposable Azure environment. Draw trust and dependency boundaries. | Deploy to Azure, check access from each identity and tear down. |
| 23. [Diagnose and recover an outage](chapters/23-diagnose-and-recover-outage.md) | Explain traces, pending age, quarantine and operator replay. Walk one request through a failure sequence. | Interrupt a real dependency and capture recovery evidence. |
| 24. [Review costs and boundaries](chapters/24-cloud-cost-and-boundaries.md) | Explain service objectives, cost drivers and how an operating constraint might justify extraction. Draw failure domains. | Record cost assumptions, residual risks and a decision to extract or retain a module. |

## Part VII · Measure before optimising

The final part compares runtime and workflow choices using distinct experiments. Readers learn what each measurement supports.

| Chapter | Explanation and figure | Exercise or evidence |
| --- | --- | --- |
| 25. [Measure generated dispatch](chapters/25-measure-generated-dispatch.md) | Explain direct handler cost, dispatcher overhead and equivalent authorisation. Draw the timed path. | Run warm measurements and publish allocations and methodology. |
| 26. [Publish one slice with Native AOT](chapters/26-native-aot-eligibility.md) | Explain generated routing and serialization metadata. Draw the AOT dependency boundary. | Publish and run the same eligibility contract checks in JIT and AOT. |
| 27. [Compare JIT and AOT fairly](chapters/27-jit-aot-comparison.md) | Explain cold starts, warmup and process memory. Draw the identical workloads with different builds. | Measure first response, peak memory, throughput and tail latency. |
| 28. [Onboard a cohort](chapters/28-onboard-a-cohort.md) | Explain the workload, completion criteria and the difference between pending and completed work. Draw intake and worker capacity. | Replay synthetic cohorts and count completed operations. |
| 29. [Scale consumers safely](chapters/29-scale-consumers.md) | Explain parallelism, ordering boundaries and contention. Draw distinct consumers and competing instances. | Add workers and verify duplicate effects remain absent. |
| 30. [Measure the cost of AI assistance](chapters/30-cost-of-ai-assistance.md) | Explain separate inference time, model quality and application latency. Draw the evaluation boundaries. | Measure correctness and cost per usable draft under a fixed workload. |
| 31. [Inject failure under load](chapters/31-failure-injection-under-load.md) | Explain recovery objectives and why averages hide backlogs. Draw the interruption and drain timeline. | Interrupt delivery, restore it and report time to drain and stranded operations. |
| 32. [Turn results into a capacity decision](chapters/32-capacity-decision.md) | Explain throughput limits, uncertainty and what changes when model or cloud configuration changes. | Write a decision record citing data, assumptions and a review trigger. |

All chapters are at **Draft**. Part I has a revised foundations manuscript. Chapters 5, 7 and 10 are expanded editorial exemplars. The [technical review guide](EXEMPLAR-REVIEW.md) gives commands and expected outcomes for those three chapters. The [reference architecture](REFERENCE-ARCHITECTURE.md) defines the shared design. The proposed eight-part edition is mapped in the publication plan. The Windows x64 eligibility executable checks already support chapters 3 and 26. End-to-end ServiceMind and cloud evidence are future milestones.
