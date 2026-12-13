# Annotated contents

The [publication plan](PLAN.md) describes how each chapter moves from draft to verified manuscript. The table labels the initial state of each chapter. A verified companion exercise can exist while its chapter is still an outline.

[Read the introduction](INTRODUCTION.md) for the running example, prerequisites and reading paths.

## Part I · From a request to a feature

The opening part follows one development database request. Readers learn enough about the system to identify who owns each decision before adding infrastructure.

| Chapter | Explanation and figure | Exercise or evidence |
| --- | --- | --- |
| 1. [The ticket that claimed approval](chapters/01-the-ticket-that-claimed-approval.md) **Draft** | Introduce evidence, authority and work owed. A context diagram shows employee, reviewer, assistant and provider. | Mark which facts a sentence in a ticket can establish. |
| 2. Run ServiceMind on a laptop | Tour the browser, HTTP endpoint, Sinew dispatch and C# policy. A sequence diagram shows where the two denials occur. | Run the [verified eligibility lab](../guide/01-onboarding-eligibility.md) as three actors. |
| 3. Name the capability that owns the decision | Separate requests, analysis and fulfilment. A module map labels the owner of the approval, suggestion and provider operation. | Decide where a proposed duration and a confirmed allocation should be written. |
| 4. Begin with a modular monolith | Compare calls inside one deployable with remote communication. A pair of diagrams separates modules from processes. | Sketch what would need to change to deploy fulfilment independently. |

## Part II · Make approval a business decision

A form now saves a request. The approval rule must hold when a user changes the request or a manager uses an older page.

| Chapter | Explanation and figure | Exercise or evidence |
| --- | --- | --- |
| 5. Submit a request as a vertical slice | Trace endpoint, validation, command, handler and view. Diagram the request and its owning module. | Submit valid and invalid tickets and inspect the response. |
| 6. Read across a tenant boundary safely | Explain projections and why a resource check must use trusted tenant context. Diagram the query filter. | Attempt to read a request from a different tenant. |
| 7. Isolate the approval policy | Compare a direct read with a write use case whose rules stay in plain C#. Show compile-time dependencies. | Exercise caller kind, reviewer scope and self-approval. |
| 8. Approve the revision you reviewed | Explain optimistic concurrency, stale decisions and cancellation. Use a revision timeline. **Draft.** | Attempt approval on revision 1 after revision 2 is committed. [Read the draft.](chapters/08-approval-revisions.md) |

## Part III · Carry the decision across a failure

Approval has to survive a process restart and trigger work with an independent owner. Readers trace the same request through persistence, delivery and compensation.

| Chapter | Explanation and figure | Exercise or evidence |
| --- | --- | --- |
| 9. Ask for work or publish a fact | Explain commands, internal events and integration events. Identify owners and consumers on a message map. | Decide who should consume `RequestApproved` and who should receive `FulfilRequest`. |
| 10. Approve while the broker is down | Explain the dual-write failure, transaction ownership and the relay. Draw the commit and delayed send. | Approve during a RabbitMQ outage and recover without repeating approval. |
| 11. Receive the same message twice | Distinguish client receipts, the consumer inbox and provider operation IDs. Show where each identifier is checked. | Replay one message and prove one local job commits. |
| 12. Recover a late provider reply | Compare a guarded state transition with a persisted saga. Diagram cancellation, late success and targeted cleanup. | Cancel while provisioning and verify the delayed reply cannot activate access. |

## Part IV · Let AI propose a plan

Start with a small catalogue and a reproducible fixture. Add local inference only after the application can explain and validate a suggestion.

| Chapter | Explanation and figure | Exercise or evidence |
| --- | --- | --- |
| 13. Establish a baseline | Explain deterministic rules, ambiguous input and manual triage. Diagram the validation boundary. | Build a held-out ticket set and record the rules baseline. |
| 14. Evaluate a small local model | Explain structured extraction, abstention, latency and memory. Draw the adapter and evaluation paths. | Compare small Ollama models using the same prompts, data and machine. |
| 15. Retrieve only permitted knowledge | Explain document retrieval, source attribution and treating retrieved text as input. Draw the tenant filter before retrieval. | Use conflicting synthetic documents and verify no cross-tenant retrieval. |
| 16. Give an agent a narrow capability | Distinguish an agent identity, an owner and a tool. Draw the trusted entry adapter and Sinew resource policy. | Permit one ticket read, deny approval, revoke access and retry. |

## Part V · Prove a qualification without sending a certificate

An external contractor enters the same request process. The chapters introduce SD-JWT when the evidence crosses an organisation boundary.

| Chapter | Explanation and figure | Exercise or evidence |
| --- | --- | --- |
| 17. Decide whether a credential helps | Compare a first-party directory check with external evidence. Draw the issuer and verifier trust boundaries. | Explain when a directory lookup is sufficient. |
| 18. Show only the required claims | Explain holder-selected disclosures and always-visible metadata. Draw the issuer–holder–verifier flow. | Present training status and inspect what the verifier receives. |
| 19. Bind evidence to the right request | Explain holder binding, issuer trust, nonce, audience, account binding and expiry. Draw the challenge exchange. | Present to the wrong account or replay a consumed challenge. |
| 20. Recheck before fulfilment | Distinguish evidence validity from current policy and approval. Draw the decision timeline. | Expire evidence after approval and verify fulfilment stops. |

## Part VI · Move the same workflow to Azure

The cloud chapters change the operational environment and repeat the original tests. Results describe the tested sandbox.

| Chapter | Explanation and figure | Exercise or evidence |
| --- | --- | --- |
| 21. Separate the web and worker hosts | Explain process boundaries, broker differences and relay wake-up. Draw local and Azure deployment views. | Decide which processes must stay active during a broker outage. |
| 22. Deploy with infrastructure as code | Explain identity, network boundaries, settings and teardown in a disposable Azure environment. Draw trust and dependency boundaries. | Deploy to Azure, check access from each identity and tear down. |
| 23. Diagnose and recover an outage | Explain traces, pending age, quarantine and operator replay. Walk one request through a failure sequence. | Interrupt a real dependency and capture recovery evidence. |
| 24. Review costs and boundaries | Explain service objectives, cost drivers and how an operating constraint might justify extraction. Draw failure domains. | Record cost assumptions, residual risks and a decision to extract or retain a module. |

## Part VII · Measure before optimising

The final part compares runtime and workflow choices using distinct experiments. Readers learn what each measurement supports.

| Chapter | Explanation and figure | Exercise or evidence |
| --- | --- | --- |
| 25. Measure generated dispatch | Explain direct handler cost, dispatcher overhead and equivalent authorisation. Draw the timed path. | Run warm measurements and publish allocations and methodology. |
| 26. Publish one slice with Native AOT | Explain generated routing and serialization metadata. Draw the AOT dependency boundary. | Publish and run the same eligibility contract checks in JIT and AOT. |
| 27. Compare JIT and AOT fairly | Explain cold starts, warmup and process memory. Draw the identical workloads with different builds. | Measure first response, peak memory, throughput and tail latency. |
| 28. Onboard a cohort | Explain the workload, completion criteria and the difference between pending and completed work. Draw intake and worker capacity. | Replay synthetic cohorts and count completed operations. |
| 29. Scale consumers safely | Explain parallelism, ordering boundaries and contention. Draw distinct consumers and competing instances. | Add workers and verify duplicate effects remain absent. |
| 30. Measure the cost of AI assistance | Explain separate inference time, model quality and application latency. Draw the evaluation boundaries. | Measure correctness and cost per usable draft under a fixed workload. |
| 31. Inject failure under load | Explain recovery objectives and why averages hide backlogs. Draw the interruption and drain timeline. | Interrupt delivery, restore it and report time to drain and stranded operations. |
| 32. Turn results into a capacity decision | Explain throughput limits, uncertainty and what changes when model or cloud configuration changes. | Write a decision record citing data, assumptions and a review trigger. |

All chapters are at **Outline** unless stated otherwise. The Windows x64 eligibility executable checks already support chapters 2 and 26. End-to-end ServiceMind and cloud evidence are future milestones.
