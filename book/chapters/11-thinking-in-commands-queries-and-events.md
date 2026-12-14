# Chapter 11. Thinking in commands, queries and events

A **query** asks for information, a **command** asks an owner to perform work, and an **event** states that something happened. These meanings describe the relationship between participants. They remain useful whether the interaction is a method call or a message delivered through a broker.

**Event-driven architecture** lets producers publish facts and consumers react independently. A producer owns the fact. A consumer owns its reaction. ServiceMind combines that collaboration with directed commands because an approved request also creates a specific allocation obligation.

This chapter establishes the vocabulary for Part III. Its diagrams describe the target durable workflow. You can work through the classification and responsibility exercises without running a broker. The concrete dispatch and outbox mechanisms appear in Chapters 13 and 14.

## Recognise an intention in the message

Priya approves Maya's three-day request. Several consequences follow. Fulfilment must obtain a database, Notifications should inform Maya, and Timeline should show the approval. A single message called ProcessRequest leaves each recipient to guess whether it is responsible for allocation.

Name the messages by their meaning. FulfilRequest is addressed to the owner of resource work. RequestApproved describes the established decision and can interest several subscribers. GetRequestStatus asks for a permitted view and leaves the business state intact.

| Message | Meaning | Responsible participant |
| --- | --- | --- |
| GetRequestStatus | Return information the caller may see. | Requests owns the answer. |
| ApproveRequest | Attempt a decision about expected terms. | Requests may accept or reject it. |
| FulfilRequest | Perform the allocation associated with O7. | Fulfilment owns progress and reconciliation. |
| RequestApproved | D4 accepted revision 2. | Requests owns the fact; each subscriber owns its response. |
| ResourceProvisioned | The provider returned a resource for O7. | Fulfilment establishes the outcome; Requests reconciles readiness. |

An imperative name is a useful convention for commands, and a past-tense name is useful for events. Names alone cannot guarantee correct semantics. A message called Approved that a consumer interprets as permission to approve something else still needs a clearer contract.

## Distinguish authority from notification

A command recipient can reject work for a documented reason. Priya's approval command may lose a revision race. FulfilRequest may arrive after cancellation. The message expresses intention, while the owner checks whether that intention can still be executed.

An event describes a fact already established by its producer. A notification consumer's outage does not make D4 cease to exist. It delays one reaction. This distinction is what allows Requests to return an honest approval confirmation while a subscriber catches up.

Avoid giving both the command and the event the same external effect. If Fulfilment creates a database when it receives RequestApproved and also when it receives FulfilRequest, one decision can initiate two allocations. Choose the initiating path and test it. In this reference design, the directed command initiates O7; the approval fact supports independent observers.

## Read the collaboration

A topology view shows logical delivery paths. An arrow labelled with a message identifies what a recipient receives. A queue shared by several worker instances distributes work among them. Separate subscriptions deliver independent copies to different owners.

```mermaid
flowchart LR
    R[Requests] -->|FulfilRequest| FQ[Fulfilment queue]
    R -->|RequestApproved| X[Approval event destination]
    FQ --> F[Fulfilment]
    X --> NQ[Notifications queue]
    X --> TQ[Timeline queue]
    NQ --> N[Notification workers]
    TQ --> T[Timeline workers]
```

*Figure 11.1. One directed obligation and two independent reactions follow the decision. Multiple notification workers share notification work; Timeline receives its own copy.*

Adding a subscriber also adds operational responsibilities. It needs a queue or subscription, a compatible contract, access to its required data and a recovery path. A subscriber introduced after publication needs history or backfill if it must show earlier decisions. Chapter 16 follows the consistency consequences. [Event-driven architecture](https://learn.microsoft.com/en-us/azure/architecture/guide/architecture-styles/event-driven)

## Follow the same decision through different message kinds

```mermaid
sequenceDiagram
    participant P as Priya
    participant R as Requests
    participant F as Fulfilment
    participant N as Notifications
    participant T as Timeline
    P->>R: Approve revision 2
    R->>R: Commit decision and outgoing records
    R-->>P: Approval accepted
    R-->>F: FulfilRequest O7
    R-->>N: RequestApproved D4
    R-->>T: RequestApproved D4
    F-->>R: ResourceProvisioned O7
```

*Figure 11.2. Dashed messages represent deferred delivery in this design. The event and command may arrive in different orders. The sequence shows responsibilities rather than a global ordering guarantee.*

1. **Inspect the incoming command.** Requests receives the expected revision and trusted caller. It checks authority and current state.
2. **Commit the local outcome.** D4 and the outgoing records become durable together. A failed transaction establishes no approval fact.
3. **Acknowledge the decision.** Priya sees accepted approval. That response has no claim that a provider already succeeded.
4. **Deliver the obligation.** Fulfilment receives O7 and records a job under its own transaction.
5. **Deliver the fact independently.** Notifications and Timeline update their own records. Either can lag while the other progresses.
6. **Reconcile the result.** Requests accepts the provisioning outcome only when the case still permits availability.

The last check prevents an authentic late outcome from reviving cancelled work. A fact can be historically true and still fail to justify a current transition.

## Choose a delivery path by asking who needs the work

Alex wants the approval to start allocation, update Maya's activity list and inform her. Before configuring a broker, ask which results the browser must wait for, who owns each delayed action and what a new consumer needs to learn about the past. A **retained stream** keeps messages for a defined period so consumers can revisit them by reading from a recorded position. That is a separate requirement from delivering a message to the current subscribers.

| ServiceMind requirement | Starting choice | Test the choice |
| --- | --- | --- |
| Decide whether seven days fits a catalogue rule. | Call the rule in the current process. | The user gets the answer without creating pending work. |
| Ensure one owning worker takes responsibility for O7. | Persist an allocation job, then use a work queue if another process must receive the instruction. | Stop the worker and confirm the accepted obligation is available when it returns. |
| Let Notifications and Timeline react independently. | Publish the approval fact to separate subscriptions. | Pause Timeline and check that Notifications can still progress. |
| Build an activity view for decisions accepted before Timeline existed. | Backfill from authoritative history. Consider a retained stream if replay is an ongoing requirement. | Compare the rebuilt view with the decision records across the cutover, including approvals that arrive during the backfill. |

The first three choices serve different needs within one application. A local calculation has no reason to wait for a remote subscriber. A directed command needs one owner even if several worker processes share the queue. An approval event can have several legitimate readers, each with its own recovery path. For a deeper comparison of queues, subscriptions and retained history, see [Designing Event-Driven Architecture](https://www.grizzlypeaksoftware.com/books/designing-event-driven-architecture).

## Separate local events from integration events

A local domain event can express a change within one module. Its handlers might update related in-memory state before the owning transaction completes. Its lifetime and transaction policy belong to the module.

An integration event crosses an ownership boundary. Its consumer may run later, deploy separately or use a different schema. That contract needs a stable wire identity, version and chosen fields. Publishing a mutable entity lets internal changes leak into every consumer.

Sinew 1.0.0-rc.2 distinguishes in-process IEvent publication from IIntegrationEvent publication configured through messaging. Local command SendAsync invokes a local handler. It does not send a remote command to a broker. The outbox and explicit message staging provide the durable handoff. Verify which API matches the promise before writing a handler. [Pinned sending and publishing guide](https://github.com/thomas-tran/sinew/blob/v1.0.0-rc.2/docs/guide/messaging/sending-and-publishing.md)

## Choose facts with useful information

RequestApproved should identify the case, revision, decision and decision time within the trusted tenant scope. It should give consumers enough information to identify their own logical work. Raw ticket text, private reviewer notes and credential presentations expose additional information to every subscriber.

A small fact may require a permitted lookup for current recipient details. That adds an availability dependency to the consumer. A richer fact reduces lookups but creates another copy of information that can become stale. Make that trade-off explicit for each field.

Current readiness is a different question from historical approval. A consumer must not assume that receiving RequestApproved means the case remains active forever. A notification can truthfully say that a decision occurred while linking to a current status view.

## A worked review of an ambiguous message

The team proposes a message called RequestProcessed with fields for the requester, duration and status. Notifications will send an email, Fulfilment will create the resource and Timeline will display progress. Ask the team which fact the producer has actually established when it emits that message.

If it means the parser recognised a catalogue item, resource creation is premature. If it means a manager approved, status needs to identify the approved revision. If it means the provider completed, creating a resource in response repeats an effect that already occurred. The ambiguous name hides three different responsibilities.

Split the contracts according to their producers. Analysis can report a candidate for an input version. Requests can report a decision for a review revision. Fulfilment can report an outcome for an operation. Consumers now have enough vocabulary to reject an interpretation that would give a message unintended authority.

This review also clarifies failure ownership. If a suggestion is wrong, Analysis and the acceptance boundary are relevant. If a decision is stale, Requests and its conditional write are relevant. If an allocation is uncertain, Fulfilment and the provider operation history are relevant. A generic processed status offers none of that direction.

### Decide whether an observer belongs in the transaction

Suppose a local audit row must exist for every accepted approval. It may belong in Requests' own transaction because it forms part of the authoritative decision record. A reporting activity is different: it can be rebuilt or delayed without invalidating the decision.

Calling both records audit does not settle their consistency requirement. State whether the record is required evidence of acceptance or a derived view for convenience. If acceptance cannot be confirmed without it, make it part of the owning commit. If it is an independent reaction, give it a delivery and recovery model.

The distinction prevents “event-driven” from becoming a reason to defer every write. Some local facts genuinely need atomic consistency. Other reactions benefit from independence. The business guarantee decides which relationship applies.

### Check the producer's visibility into consumers

Requests should know that it owes a fulfilment operation. It need not know how many presentation views currently observe RequestApproved. That separates business intention from operational topology.

The deployment still needs to provision and monitor the observer paths. Decoupling the producer's business code does not remove responsibility for configuring the complete environment. A missing Timeline binding can lose future activities even though approval and Fulfilment work correctly. Contract and topology verification therefore belong beside the message classification exercise.

## Walk from a browser action to three owned effects

Take a blank page and write the promise made by each participant. Priya asks Requests to approve displayed revision 2. Requests either refuses that attempt or commits D4 for those terms. Fulfilment owes one allocation identified by O7. Notifications owes a delivery attempt under its notification policy. Timeline owes an activity entry. There are four distinct effects after the browser intention, with different owners.

1. **Classify the incoming intention.** ApproveRequest is a command because it asks Requests to change business state. The command can be refused, including when the revision is stale.
2. **Identify the accepted fact.** After commit, RequestApproved describes D4. Its past-tense name is meaningful because the producer can establish that decision.
3. **Name required work.** FulfilRequest is a directed command because one logical owner must undertake O7. Its contract states the required terms and identity.
4. **Separate optional reactions.** Notifications and Timeline interpret the fact according to their own responsibilities. Neither becomes the allocation owner by observing approval.
5. **Inspect completion evidence.** A consumer receiving a message establishes less than its transaction committing. The provider creating a resource establishes another, later effect.

The command can be delivered through a queue and still have one logical recipient. Several worker instances may cooperate for that recipient. The event can have two recipients even if the producer makes one publication. Delivery topology implements those meanings. It should not leave ownership to whichever worker happens to receive first.

## Distinguish CQRS from a distributed deployment

**Command Query Responsibility Segregation**, abbreviated CQRS, separates operations that change state from operations that return information. A command can return a receipt or identifier, so the distinction concerns its purpose and responsibility. It does not require a rule that every write return nothing.

At the smallest scale, ServiceMind can use separate command and query types over the same relational database and deployment. A review query returns the fields Priya may see. An approval command checks current authority and expected revision. They can use different shapes without introducing a second database.

A separate read model is a further choice. It can simplify a costly reporting query or let a view evolve independently. It also introduces a refresh or delivery path. If that path is asynchronous, the view can lag. Chapter 16 examines the consequences. Do not infer a distributed data architecture merely from the existence of two message interfaces.

The distinction improves the AI boundary too. Asking for status is a query. Asking an assistant to propose terms creates a candidate analysis result, with its own attempt history. Asking Requests to accept those terms changes the authoritative case. Giving those operations explicit contracts makes accidental authority easier to find.

## Resolve a failed command without inventing an event

Suppose Priya attempts revision 1 after revision 2 has been saved. The command is validly formed, but the attempt cannot be accepted. Return the documented conflict through the authorised operation. Do not publish RequestApproved because no such fact exists.

An audit record can describe an attempted action. Its contract and visibility differ from the business event for a committed decision. Timeline may show accepted business changes while a protected security audit records denied attempts. Combining those records without a distinction can make a failed attempt appear to have changed the case.

This is a general naming test. Ask what a consumer is entitled to believe after reading the message. If the answer depends on consulting logs to discover whether the producer actually committed, the contract needs a clearer meaning.

## Exercise and worked reasoning

Classify the following proposals before choosing a transport.

| Proposed operation | Suitable meaning | Design question |
| --- | --- | --- |
| Send Maya the latest case status | Query for current state, then a notification command | Who may read the status, and who owns delivery? |
| Record that a manager approved | Event after the owning commit | Which decision and terms does it identify? |
| Allocate the approved database | Directed command | What operation key survives retry? |
| Show team approval activity | Independent event reaction | How does the view catch up after an outage? |

Now make Finance reserve funds before allocation. Simply subscribing Finance to the fact leaves Fulfilment free to run first. If reservation is mandatory, the workflow must represent awaiting funds and issue allocation only after an accepted reservation. The command/fact distinction helps reveal that missing coordination requirement before a broker is configured.

[Book contents](../CONTENTS.md) · [Previous chapter](10-modelling-business-rules-approvals-and-concurrency.md) · [Next chapter](12-designing-event-contracts-and-integration-boundaries.md)
