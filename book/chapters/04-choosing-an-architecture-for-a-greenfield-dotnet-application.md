# Chapter 4. Choosing an architecture for a greenfield .NET application

**Manuscript draft · Proposed design and exercise**

The first ServiceMind team has one developer who can change the request screen and the provider simulator on the same day. An early split into several services would require the team to coordinate deployment, credentials and outages immediately. What can it learn first from one host?

## Compare three starting points

| Starting design | What the first team gains | Cost or limit that matters here |
| --- | --- | --- |
| One application organised by technical layer | Familiar navigation for a team maintaining several simple screens | A change to approval may cross shared services and DTOs used by unrelated features. |
| One deployable organised by capability and slice | One debugger and release, with explicit owners for rules and writes | Module boundaries require deliberate review because all the code can run in one process. |
| Independently deployed services from the outset | Separate credentials, scaling and release schedules | A two-person team must immediately manage contract compatibility, network outages and several deployments. |

Choose the middle design for this edition. A tenant-scoped read can project directly from its module’s storage. An approval rule can be tested in plain C#. A provider effect deserves a durable operation and recovery path. These choices concern different features within the same deployable. Counting projects or insisting that every endpoint use an identical sequence of classes would obscure the decisions the reader needs to learn.

## Place the business boundaries inside one deployable

A deployable is the unit you release and operate. A module is the unit that owns a capability. A slice describes one operation end to end. Start with a modular monolith so the process and deployment remain simple while the business boundaries remain visible. In the eligibility lab, a direct read of catalogue facts is practical. In a persistence-heavy write slice, a stable business decision might deserve an inward-facing port.

An inbound HTTP call and an outbound provider call have different failure guarantees even when the code doing both starts in the same process. Define the necessary durability by consequence. An approved provider operation must survive a restart. A calculation repeated from fixed input generally needs no outgoing record.

## Follow the request

```mermaid
sequenceDiagram
    participant A as Browser
    participant B as Host
    participant C as Requests module
    participant D as Catalogue port
    participant E as Worker
    A->>B: Request review
    B->>C: Dispatch typed operation
    C->>D: Look up approved service code
    D-->>C: Catalogue limits
    C-->>B: Proposal and policy result
    B-->>A: Review screen
    opt Later, after approval commits
    E->>C: Read durable work through its published boundary
    end
```

*Figure 4.1. The host composes local features. Work with a durable consequence can later move behind a recorded message contract.*

## Walk through the steps

1. **Locate the composition root.** The host reads configuration and wires endpoints, policies and adapters. Keep decisions such as the duration limit within the capability that uses them.

2. **Use local collaboration for immediate answers.** If Requests can obtain a catalogue rule through its published interface in the same process, keep it there. Tests can exercise the interface without faking remote timeouts.

3. **Decide which work must outlive the host.** A provider call after approval needs durable intent and an identifiable operation. Even when a background worker shares the host, its work must be discoverable after a restart.

4. **Protect dependencies.** Make module internals private where practical. A query may directly project its own data. A shared approval rule can live in plain C# and stay independent of ASP.NET Core or persistence.

5. **Outline the extraction.** Separate fulfilment only after an observed need such as distinct provider credentials or independent scaling. Give its worker a contract, data ownership, identity, telemetry and a rollback path. Run the same business tests across the new boundary.

### Follow a small feature across both layouts

In the local process, the review endpoint invokes Requests through Sinew. The operator starts the same application to see both HTTP and worker traces. After a split, the review endpoint still sends the same in-process request. The relay delivers a versioned command to a worker with its own identity. A developer can verify that the split preserves the important property by pausing the worker immediately after approval. The request remains approved and the command stays discoverable. The deployment moved execution. The decision and its transaction still belong to Requests.

## Exercise and expected evidence

Sketch the current app as one box containing modules. Draw a second version with fulfilment as a worker. On both, mark the process that can approve, the owner of the operation and where a pending operation persists. If the diagram changes all three merely because the deployment changed, revisit the boundary.

## Trade-offs and limits

A monolith still needs schemas, module APIs and tests that catch coupling. A separate worker increases isolation and introduces remote failure and deployment coordination. Choose a change that resolves a specific constraint and name the new overhead in the decision record.

## Make a greenfield deployment decision

Imagine you have a two-person team, one provider simulator and no production traffic measurements. You can release all features together. The first operational requirement is clear: an accepted decision must survive a restart. A separate network service could satisfy that requirement, but process separation alone gives no durability. A worker can lose an in-memory job just as easily in a second container as it can in the web process.

Start by drawing two views. The first shows which module may write each record. The second shows which components start, fail and need credentials together. In the local target, Requests and Fulfilment can run in one application while retaining separate write ownership. PostgreSQL holds their durable state. RabbitMQ carries messages across the logical boundary. Later a web host and a worker host can consume the same contracts while using different identities. The eligibility lab currently needs only the web process.

```mermaid
flowchart TB
    subgraph Local[Proposed local deployment]
        H[Web host with hosted workers]
        P[(PostgreSQL)]
        B[RabbitMQ]
        S[Provider simulator]
        H -->|Decisions and durable jobs| P
        H <-->|Relay and consumers| B
        H -->|Operation key| S
    end
    subgraph Split[Proposed deployment after extraction]
        W[Web host] -->|Decision and outbox| D[(PostgreSQL)]
        R[Relay and workers] -->|Poll and persist effects| D
        R <-->|Commands and facts| Q[Broker]
        R -->|Scoped provider access| F[Provider]
    end
```

*Figure 4.2. The local and split layouts put the same business contracts in different processes. In the split layout the web process can accept a decision while the worker is stopped. The relay must be able to wake from pending database work.*

### Walk an extraction decision through a failure

1. **Write down the reason.** Suppose policy now requires that the browser-facing host cannot allocate a resource. Separate process identities can enforce a privilege boundary even if traffic volume is small.
2. **Trace the existing transaction.** Requests must still commit the decision and outgoing records together. Moving the provider worker does not give it ownership of approval.
3. **Move one responsibility.** Deploy the worker with permission to receive its command, write its operation state and call the simulator. Remove provider privileges from the web identity.
4. **Stop the worker.** Approve a case. The request screen should report pending fulfilment and the obligation must remain visible. Restart the worker and reconcile the logical operation. Record observations at each boundary.
5. **Test the reason for extraction.** Attempt the provider operation using the web identity. A successful allocation would defeat the purpose of the change even if every happy-path test passed.
6. **Decide whether to keep the split.** Review recovery, privileges, operating effort and the ability to roll back to a compatible worker. A second deployment has an owner and a support cost.

### Foundations checkpoint

A purchasing team wants to reuse the design for a supplier quote. Begin with one case, a version of the quoted terms and a person authorised to accept it. Treat funds reservation as a separate operation whose owner can report success or refusal. Ask whether the purchaser’s decision remains valid if reservation fails. In one organisation the status might be “approved, awaiting funds”. In another, approval is provisional until a reservation exists. That policy determines the state machine.

By the end of Part I, a reader should be able to draw those two versions, choose where each write happens and name the observation that distinguishes them. Part II returns to Maya’s simpler request and follows one operation through its endpoint, Sinew dispatch, rule and response.

## Carry the decision forward

Part II turns the provisional eligibility demo into a saved request.

[Book contents](../CONTENTS.md) · [Previous · 3. Introducing ServiceMind, our reference application](03-introducing-servicemind-our-reference-application.md) · [Next · 5. Rethinking traditional layered architecture](../CONTENTS.md)
