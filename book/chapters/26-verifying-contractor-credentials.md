# Chapter 26. Verifying contractor credentials

**Manuscript draft · Proposed design and exercise**

A verifier sees a valid training claim. The same bytes arrive again under another account. A valid issuer signature proves where a claim came from. The application still needs to verify who is presenting it, which challenge it answers and which request it can support.

## The design

Require holder binding for this exercise. The issuer associates the credential with a holder-controlled key. A presentation demonstrates possession of that key and commits to the presentation data. The verifier supplies a fresh challenge and expects its own audience identifier. These checks tie the proof to a session. The application separately needs an approved mapping between the credential subject and the signed-in contractor.

Use the library for protocol verification. Keep the challenge, account mapping and policy in ServiceMind. The challenge record binds nonce, expected audience, authenticated tenant and account, request ID and revision. Its lifetime and consumption rules are part of the write design.

## Follow the request

```mermaid
sequenceDiagram
    participant A as Contractor
    participant B as ServiceMind
    participant C as Challenge store
    participant D as SD-JWT verifier
    A->>B: Request evidence challenge for R42 revision 2
    B->>C: Save short-lived challenge and account binding
    B-->>A: Nonce and expected verifier
    A->>B: Return selected disclosures and holder proof
    B->>D: Verify against trusted issuer and challenge
    D-->>B: Verified subject and training claims
    B->>C: Consume challenge and record evidence atomically
```

*Figure 26.1. Protocol verification comes before a conditional local write. The write consumes the challenge and records only the needed outcome.*

## Walk through the steps

1. **Issue a fresh challenge.** Authenticate the contractor and verify access to the request. Store a random nonce with a short expiry. Associate it with the requested revision.

2. **Verify the protocol.** Use configured issuer trust, permitted algorithms and expected audience. Check validity, disclosure digests, required holder proof, freshness and nonce. Do not let a token select arbitrary trust material.

3. **Verify the business association.** Match the subject to the signed-in contractor through the trusted mapping. Check the course, validity and tenant policy. Resolve whether both parties are speaking about the same person.

4. **Consume once.** Require the challenge to remain unused, in time and on the same revision at the write. Commit consumption and the minimal evidence record together to defeat two concurrent submissions.

5. **Keep the approval independent.** Show the verified evidence to the reviewer. Policy still decides eligibility and the manager still has to approve.

### Make the challenge a stored state transition

Before a presentation arrives, store nonce N8 against account C42, tenant Inventory, request R42 and revision 2. The server obtains those expected values from its record. When two identical presentations arrive almost together, both may pass the cryptographic checks. A conditional update consumes N8 for only one of them. If the request revision changed meanwhile, neither presentation can establish evidence for the replacement. The same transaction records the narrow evidence outcome. Test the concurrent submissions with separate connections.

## Exercise and expected evidence

Exercise a correct presentation, the wrong audience, a second account, a changed revision, expired evidence and a concurrent replay. A second write must create no second evidence acceptance. Use synthetic credentials only. [RFC 9901](https://www.rfc-editor.org/rfc/rfc9901.html) defines the cryptographic pieces. The ServiceMind integration remains planned.

## Trade-offs and limits

A proof of possession shows control of a key under the specified conditions. Account identity and programme eligibility require additional context. Issuer rotation, status and privacy review are separate production design work. Keep any raw capture confined to the synthetic test.

## Carry the decision forward

Chapter 27 checks what happens when this evidence is older than the decision it supported.

[Book contents](../CONTENTS.md) · [Previous · 25. Understanding selective disclosure with SD-JWT](25-understanding-selective-disclosure-with-sd-jwt.md) · [Next · 27. Integrating verifiable evidence into business workflows](27-integrating-verifiable-evidence-into-business-workflows.md)
