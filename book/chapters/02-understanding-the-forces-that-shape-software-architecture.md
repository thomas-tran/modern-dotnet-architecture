# Chapter 2. Understanding the forces that shape software architecture

Alex demonstrates a simple approval screen to the ServiceMind team. It saves Priya's decision, asks another system to create the database and sends Maya an email. On the first run, everything works. Oliver, who supports the service when something goes wrong, asks Alex to repeat the demonstration while the email system is unavailable. Priya's screen now reports an error. She has no way to tell whether her decision was saved.

Sarah, the security architect, spots a different problem. The example looks up the case from the number in the browser address. What prevents a manager from another tenant from opening the same case? The approval button can work correctly in a demonstration while the system still mishandles a failure or reveals a private request.

An **architectural force** is a requirement or constraint that shapes a design. Letting a manager approve a request is a **functional requirement**. Keeping that decision recoverable during an email outage is a **quality attribute** of the operation. A **constraint** limits the team's choices. For example, developers must be able to run the first exercise on their own computers.

## Identify the part that can fail

A **component** is an identifiable part of the software with a responsibility. A **dependency** is something it needs to do its work. A calculation may depend on code in the same running program, called a **process**. A notification depends on an email service that may be unreachable. Those two dependencies fail differently.

A **client**, such as a browser, asks the application to perform work through an **endpoint**. An endpoint is an address the application accepts requests at. The browser and application exchange those requests and responses using the web protocol **HTTP**. If the browser stops waiting, the application may already have saved the decision.

**State** is recorded information about the application's current or past condition. Work the application has accepted but still owes is a **pending obligation**. A **worker** can discover that work and continue it after the browser interaction ends. A **projection** is a view of selected information, such as the items shown in Maya's activity list. The view may reflect a different point in time from the record that holds Priya's decision.

## Functional behaviour and quality attributes

Apply the functional and quality distinction to the same operation. The application lets a manager approve a request. The approval may need to preserve tenant isolation, remain available during a notification outage, or be understandable enough for an operator to diagnose a delay.

The same feature can satisfy its functional requirement in a demonstration and fail a quality requirement in ordinary use. If the approval endpoint can reach every case by identifier, it may approve successfully while exposing another tenant’s records. If email runs inside the HTTP request, it may work until the mail provider becomes slow.

Describe quality in the context of an operation. “Secure” offers little guidance until the team specifies who must be denied and what information the response may expose. “Reliable” needs a definition of which work must survive which interruption.

| Attribute | Question for ServiceMind | Observation that supports an answer |
| --- | --- | --- |
| Maintainability | How widely does a catalogue-rule change spread? | The team can identify the rule’s owner and the affected tests. |
| Reliability | Can accepted work disappear after restart? | Approval and the pending allocation remain recoverable. |
| Availability | Can a reviewer act while notifications are unavailable? | Approval can commit and notification remains pending. |
| Security | Can a manager read a case in another tenant? | The lookup and response preserve that boundary. |
| Performance | How long does an operation take under a stated load? | Measured latency and error rate for the specified workload |
| Operability | Can support locate a delayed allocation? | The case leads to its operation and latest known outcome. |

Each observation has a scope. A local restart experiment says something about that recovery path. It does not establish behaviour for every possible infrastructure failure. The book will report results at the level the exercises can demonstrate.

## Maintainability begins with reasons to change

Suppose ServiceMind changes the maximum development database duration from seven days to five. A developer should be able to find the authoritative rule, update it and identify which behaviours require rechecking. If three endpoints each contain their own limit, the change can leave inconsistent answers.

Now suppose the review page needs an extra display column. Reusing the same object for intake, approval and display can cause that small UI change to affect several contracts. Sharing has reduced duplicate declarations while increasing coordination.

**Maintainability** concerns the effort and confidence involved in changing the application. **Cohesion** describes how closely the responsibilities within a component belong together. A feature with its input, validation and result is cohesive when those pieces change for the same business reason. **Coupling** describes dependencies between components. A shared mutable request object can couple several features because each must accommodate changes needed by the others.

The design goal is to make expected changes understandable. ServiceMind shares catalogue policy where several operations must agree on it. A review projection can own the fields its screen needs. A model suggestion has its own version and history because it can change without altering an accepted approval.

These decisions require judgement. A new interface for every method can make navigation harder without protecting a meaningful boundary. Equally, placing every operation in one service can hide dependencies until a small change breaks unrelated work. **Vertical slices** group code around individual application operations. They and explicit dependency boundaries give us tools for managing those situations in Part II.

## Reliability changes the meaning of success

**Reliability** concerns whether the application preserves its intended behaviour under the conditions it is designed to handle. For approval, that includes remembering a committed decision and recovering accepted follow-up work. A favourable response on one healthy run establishes much less than that requirement.

Consider the approval endpoint again. The database accepts the decision, then email fails. If the endpoint returns a generic server error, Priya may click Approve again. What should a repeat do? The answer depends on what already committed.

ServiceMind treats the recorded decision as durable. Email delivery can catch up independently. The status presented to Priya should therefore distinguish accepted approval from delayed notification.

```mermaid
sequenceDiagram
    participant P as Priya
    participant A as Approval operation
    participant D as Durable store
    participant N as Notification worker
    P->>A: Approve current terms
    A->>D: Record decision and notification obligation
    D-->>A: Commit confirmed
    A-->>P: Approval recorded
    N->>D: Discover pending notification
    N->>N: Delivery fails
    Note over D,N: Decision remains recorded and notification remains pending
    N->>N: Retry when the dependency recovers
```

*Figure 2.1. The design records accepted work before acknowledging it. Notification recovery happens after the reviewer has received confirmation. The later messaging chapters implement this durable handoff.*

This arrangement introduces more state and operational responsibility than a direct email call. Someone must monitor pending work and investigate persistent failures. The trade-off is worthwhile here because a notification outage should not require a manager to repeat a business decision.

A different application can reasonably choose another policy. If an emergency workflow promises confirmed delivery to an on-call responder, delivery is part of the outcome the caller requires. An architecture review must establish the promise before choosing the handoff.

## Availability has a boundary

**Availability** concerns whether an operation can be used when it is needed. Discuss it for a particular operation and its required dependencies. Reading an existing case, recording approval and allocating a resource can have different availability during the same outage.

A system can remain available for one operation while another waits. During a resource-provider outage, Maya can still read her case, and Priya can still record approval if the application can preserve the work owed. Provisioning remains delayed.

This is more informative than declaring the entire service healthy or unhealthy. Oliver needs to observe the approval path, pending allocations and provider outcomes separately. A **health probe**, a request that checks whether a service is running or ready, gives limited information about work that has waited for an hour.

Data-store availability is a different constraint. If Requests cannot establish that its decision committed, it cannot confidently confirm approval. Telling Priya that an uncertain decision succeeded would make the interface easier to use briefly and harder to reconcile later.

Use the business operation as the unit of discussion. Identify the dependencies it needs to complete now and those it can wait for. Then ensure that waiting work has an owner and a durable representation.

## Security depends on relationships

Authentication establishes a caller’s identity. Authorisation determines what that caller may do in a given context. A manager role can be a useful input, but approval also depends on which resource and requester are involved.

Sarah’s question about team membership changes the lookup. ServiceMind needs the caller’s verified tenant and a trusted assignment to the relevant team. It also prevents a reviewer from approving their own request. Those facts come from the application and identity boundary.

The assistant adds a delegation relationship. Acting for Priya does not erase the assistant’s identity. The application needs to decide which operations an assistant may invoke and which require a human decision. Restricting the buttons shown in a tool interface can help users understand the intended flow. The server still checks each attempted operation.

Security also shapes the data returned. A caller who cannot read a case should not learn its current revision from a conflict response. The team must choose the public response and verify its contents as well as its status code.

## Performance and complexity require a stated workload

**Latency** is the time between a defined start and finish for one operation. **Throughput** is the number of completed operations per unit of time. A **workload** specifies the operations, data and arrival pattern being measured. State these boundaries before comparing results.

“Fast onboarding” combines several different waits. An eligibility calculation may finish quickly, a manager may review tomorrow, and a resource provider may take minutes. Timing the initial HTTP response alone cannot establish how long onboarding takes.

Define a measurement interval before optimising. For the local eligibility exercise, measure a request from HTTP input to its response. For fulfilment, measure approval commit to visible readiness. Human review time is a separate part of the user journey. A system can improve worker throughput while users still wait for approval.

The measurements can justify different choices. A model consuming most of a worker’s memory may deserve its own host. A few extra microseconds of dispatch may be irrelevant to a provider operation taking seconds. The runtime is the software that executes the application. Chapter 35 measures a first response separately from the allocation journey.

Every mechanism also adds complexity. A message broker creates delivery, retry and monitoring responsibilities. A local model creates versioning and evaluation work. The design should connect each cost to a requirement the team has chosen to satisfy.

## Walk through an architectural review

An **architectural scenario** makes a quality requirement concrete. Identify an actor, an action or disturbance, the affected operation, the expected response and the evidence that would establish it. The scenario below follows that structure.

Use the following review for the proposed approval path.

1. **Name the operation.** Priya accepts the complete terms currently displayed for Maya’s case. Identify the recorded decision as the immediate outcome.
2. **Name one disturbance.** Stop notification delivery while keeping the decision store available.
3. **Choose the expected behaviour.** Priya receives confirmation of approval. Maya can see that allocation is pending. Notification remains recoverable.
4. **Identify the necessary structure.** The decision and notification obligation must survive together. A worker needs to discover and retry the obligation.
5. **Define the evidence.** Inspect the saved decision, pending work and eventual delivery. Repeating approval must leave one intended decision.
6. **Record the cost.** The team accepts a worker and backlog monitoring. Agree who investigates work that remains pending.

Repeat the review with a cross-tenant read. This time the expected outcome is a denial with no disclosed case details. The design needs a trusted caller context and a scoped lookup. A worker or retry policy contributes little to that particular requirement.

## Decide which features must survive the email outage

Alex could disable the entire service when email is unavailable. He could accept every action and keep no notification record. Neither response meets Priya’s need for a clear decision and Oliver’s need to recover the work.

Start with the requirement for each operation. During an email outage, reading and approving a case should still work if the case store is available. Approval then creates a durable obligation to notify Maya. A dashboard may show that the notification is pending. When the store itself is unavailable, ServiceMind cannot reliably confirm a new approval, so the same response policy cannot apply.

Now change the requirement to “a case counts as escalated only once a responder has acknowledged receipt”. The confirmation belongs to a different operation. The interface can show an escalation in progress and the time at which someone accepted it. Naming the user-visible promise tells the team where the dependency matters.

## Exercise the trade-off

A support dashboard lists approved requests awaiting resources. The dashboard receives updates asynchronously. An allocation completes while its update consumer is paused.

Should the dashboard temporarily show an old status? For an investigation screen, that may be acceptable if the delay is visible. Should clicking Retry from that screen create another resource? That action must consult current authoritative state and the original operation before proceeding.

Explain this distinction in a review note. Name the tolerated delay, the operation whose correctness must hold, and the evidence a test would collect. This gives a concrete foundation for the local application tour in Chapter 3.

[Book contents](../CONTENTS.md) · [Previous chapter](01-the-architecture-behind-a-simple-request.md) · [Next chapter](03-introducing-servicemind-our-reference-application.md)
