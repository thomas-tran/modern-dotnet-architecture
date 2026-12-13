# Chapter 4. Begin with a modular monolith

**Manuscript draft · Proposed design and exercise**

The first ServiceMind team has one developer who can change the request screen and the provider simulator on the same day. An early split into several services would require the team to coordinate deployment, credentials and outages immediately. What can it learn first from one host?

## The design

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

## Carry the decision forward

Part II turns the provisional eligibility demo into a saved request.

[Previous chapter](03-business-capability-ownership.md) · [Book contents](../CONTENTS.md) · [Next chapter](05-submit-request.md)
