# Chapter 20. Recheck before fulfilment

**Manuscript draft · Proposed design and exercise**

A contractor presents valid training evidence. Priya approves the case late in the day. The worker picks up the command the next morning, when the training validity has expired. The approval records a real decision from yesterday. It does not necessarily authorise the next action today.

## The design

Define evidence validity, eligibility and approval separately. Evidence answers whether an issuer attests to a fact within a defined window. Policy determines whether that fact still meets the requirements. Approval authorises terms under the chosen business policy. The fulfilment worker must decide which prerequisites must remain true at execution time.

For ServiceMind's exercise, require current evidence at fulfilment. Bind the worker's check to the approved revision and operation. A blocked operation waits for authorised review or fresh evidence. Define separately whether a new presentation can resume an approved case or requires a new human decision. The first lab takes the conservative path and asks for renewed review.

## Follow the request

```mermaid
sequenceDiagram
    participant A as Contractor
    participant B as Requests
    participant C as Manager
    participant D as Fulfilment
    participant E as Provider
    A->>B: Submit current training evidence
    C->>B: Approve revision 2
    B-->>D: Stage operation O7
    D->>B: Check approval and evidence validity now
    alt Evidence expired
    D->>B: Record blocked operation
    B-->>A: Request renewed evidence and review
    else Evidence still valid
    D->>E: Execute O7
    end
```

*Figure 20.1. Fulfilment checks the current terms and evidence before acting. Expiry leaves the previous decision history intact.*

## Walk through the steps

1. **Set the time semantics.** Use a controllable clock and store the verification and expiry instants. Define exactly when evidence becomes expired.

2. **Record the decision context.** Store the request revision and reference to the evidence relied on. Keep enough provenance for review without storing a raw presentation in the ticket.

3. **Verify at the boundary.** Before calling the provider, confirm request status, approved revision, operation and current evidence. A broker message is an instruction to check and act.

4. **Handle changes safely.** If evidence or policy fails, record an actionable reason and withhold the provider call. If changes occur while a call is in flight, reconcile the outcome and apply targeted compensation when necessary.

5. **Resume through policy.** Require a new review in the first exercise. Make the resumption rules clear to the contractor and preserve the old decision history.

### Review the race the second check cannot close

At 09:59 the worker observes valid evidence and a current approval. It calls the provider. At 10:00 the evidence expires while the call is in flight. At 10:01 the provider reports success. The second check protects the instant it runs. For this lab, specify whether the policy applies at initiation, completion or both. Under the stricter policy do not surface a ready resource after expiry. Record the provider result and reconcile or clean up the specific operation. This is the same recovery shape as a late success after cancellation.

## Exercise and expected evidence

Use a test clock, accept evidence for one hour, approve at minute 50 and claim at minute 61. Expect no provider operation and a visible renewal request. Repeat just before expiry. Add a changed revision case and count provider calls. A failure that merely hides an allocated resource is especially important to detect.

## Trade-offs and limits

A recheck and a remote call are separate actions. There is a race if requirements change between them. Stronger protection may need provider-side controls or an authorisation lease with defined semantics. Document residual risk and reconcile every uncertain provider outcome.

## Carry the decision forward

Part VI repeats those rules in a cloud deployment with distinct process identities and failure points.

[Previous chapter](19-bind-credential-evidence.md) · [Book contents](../CONTENTS.md) · [Next chapter](21-web-and-worker-hosts.md)
