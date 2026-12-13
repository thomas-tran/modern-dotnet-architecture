# Chapter 2. Understanding the forces that shape software architecture

An **architectural force** is a requirement or constraint that influences a software design. It can come from the work users need to perform, the information they must protect, the failures the application must recover from, or the resources available to build and operate it.

A **functional requirement** describes behaviour, such as allowing a manager to approve a request. A **quality attribute** describes a property of that behaviour, such as how quickly it responds, who may use it or what survives a restart. A **constraint** restricts the available choices, for example a requirement that contributors can run the first example locally.

The purpose of this chapter is to turn those broad requirements into situations the team can explain and test. A design decision becomes easier to judge when it identifies a specific operation, a disturbance and an observable result.

## Define the terms used in the review

A **component** is an identifiable part of the software with a responsibility. A **dependency** is something it needs to perform its work. An approval operation can depend on stored review facts. A notification operation can depend on a mail provider.

**State** is recorded information about the application’s current or past condition. A **durable** record survives the application process stopping. To **commit** a database change is to accept it as part of stored state. A **rollback** abandons the changes in a failed transaction. A transaction groups changes into a unit of work; the concurrency chapters examine its guarantees in detail.

A **worker** executes tasks outside the immediate interaction with a user. A **pending obligation** is work the application has accepted but has yet to complete. A worker needs a way to find that work again after interruption.

An **HTTP endpoint** is an application address that accepts a request and returns a response using the web protocol HTTP. A **tenant** is an organisation or partition whose data and permitted users the application keeps distinct. A **projection** is a view containing selected information for a particular reader or screen.

The next distinction concerns where those responsibilities execute.

## Place a request in its running environment

A **client** asks an application to perform an operation through an endpoint. The browser is one client. A **process** is a running program. The web process handles HTTP interactions, while background work can execute in that process or another host.

A dependency can therefore be a code reference, another process or an external system. Those relationships have different failure modes. A duration calculation within a process cannot suffer a network disconnection halfway through that calculation. A provider call can. A database commit can succeed even if the response to the client disappears.

The review scenarios below use those distinctions. When somebody asks whether the application remains available, ask which endpoint they mean and which dependencies it needs. When they ask whether information is safe, ask which tenant, actor and operation define the boundary. The answers turn broad quality goals into design choices.

## Bring the design to review

Alex sketches a quick implementation of Maya’s request. A web endpoint checks the duration, saves approval, calls the resource provider and sends an email. The sequence is easy to read. In a demonstration with every dependency available, it works.

Sarah, the security architect, asks whether the endpoint checks which team the reviewer manages. Oliver, the operations engineer, asks how he will recover a request after the provider times out. Priya asks whether a failure to send email means she must approve again. The implementation needs answers to all three.

These questions are architectural forces. They describe pressures on the design arising from business rules, user expectations, operating conditions and the team’s ability to maintain the application. This chapter explains the principal forces in ServiceMind and shows how to turn broad goals into scenarios that a developer can evaluate.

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

This is more informative than declaring the entire service healthy or unhealthy. Oliver needs to observe the approval path, pending allocations and provider outcomes separately. A successful HTTP health probe gives limited information about work that has waited for an hour.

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

The measurements can justify different choices. A model consuming most of a worker’s memory may deserve its own host. A few extra microseconds of dispatch may be irrelevant to a provider operation taking seconds. The runtime experiments later in the book isolate those costs so a reader can attribute them correctly.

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

## Exercise the trade-off

A support dashboard lists approved requests awaiting resources. The dashboard receives updates asynchronously. An allocation completes while its update consumer is paused.

Should the dashboard temporarily show an old status? For an investigation screen, that may be acceptable if the delay is visible. Should clicking Retry from that screen create another resource? That action must consult current authoritative state and the original operation before proceeding.

Explain this distinction in a review note. Name the tolerated delay, the operation whose correctness must hold, and the evidence a test would collect. This gives a concrete foundation for the local application tour in Chapter 3.

[Book contents](../CONTENTS.md) · [Previous chapter](01-the-architecture-behind-a-simple-request.md) · [Next chapter](03-introducing-servicemind-our-reference-application.md)
