# Chapter 17. Decide whether a credential helps

**Manuscript draft · Proposed design and exercise**

A contractor requests a seven-day database. Their employer maintains training records, but Maya's company does not want to store the contractor's full certificate. A training assertion can answer one eligibility question while leaving the rest of the request workflow intact.

## The design

First ask where the authoritative record lives. An internal employee can often be checked through the organisation's directory or training system. An external contractor may need to present evidence from a trusted issuer. A selectively disclosed signed token lets the holder present chosen claims from a credential. The verifier still decides which issuers and claim meanings it accepts.

Model this as an optional evidence adapter. The request keeps its existing authority path. A verified training assertion can satisfy one eligibility condition. The manager still makes the decision and the worker still checks it before acting.

## Follow the request

```mermaid
sequenceDiagram
    participant A as Contractor
    participant B as ServiceMind
    participant C as Directory or credential verifier
    participant D as Reviewer
    A->>B: Request development database
    B->>C: Check training evidence for applicant
    C-->>B: Accepted evidence or missing condition
    B->>B: Evaluate catalogue rules
    B->>D: Show eligible request for human review
```

*Figure 17.1. The evidence check supplies an input to policy. It does not create a manager decision.*

## Walk through the steps

1. **State the relying decision.** The workforce policy needs current secure development training. It does not need exam marks, an employment file or a copy of a certificate.

2. **List authoritative sources.** For an employee, query a trusted first-party record if the organisation has one. For a contractor, decide which outside training issuers and course attestations will be accepted.

3. **Compare simpler options.** A live verification endpoint can provide a narrow answer when both organisations already have a working integration. A holder presentation helps when evidence is portable and the holder should choose what to share.

4. **Specify failure behaviour.** Missing, expired or unverifiable evidence sends the case to manual review or denial according to policy. Keep approval pending until requirements are met.

5. **Limit the retained record.** Keep only the evidence necessary to justify and recheck the decision. Agree a retention policy and review what appears in logs, events and prompts.

### Compare the evidence choices directly

| Situation | Sensible first design | What the service desk learns |
| --- | --- | --- |
| A current employee in the same directory | Query the first-party training system | Current known status for the same account |
| Two organisations already exchange verified facts | Call a purpose-specific verification endpoint | A fresh narrow answer and a source |
| A contractor has portable evidence from an accepted issuer | Verify a selective presentation | The required asserted claims and binding information |

Review which party is available when the check happens. A presentation can remove a dependency on synchronous verification of claims, while revocation policy may still require a current status check. The issuer relationship and acceptance rules deserve their own decision record.

## Exercise and expected evidence

For internal staff, an external contractor and a visitor, write the minimum facts required and who can attest to them. Cross out fields irrelevant to the decision. Identify a case where selective disclosure would add cost with little benefit and a case where it materially reduces collection.

## Trade-offs and limits

A credential cannot make an untrusted issuer trustworthy. Someone must maintain issuer trust, subject matching, claim interpretation and revocation expectations. For the book lab use a local issuer, holder and verifier with fictional data and test keys.

## Carry the decision forward

Chapter 18 constructs a presentation that lets the verifier see the training assertion without receiving an exam score.

[Previous chapter](16-bounded-agent-capabilities.md) · [Book contents](../CONTENTS.md) · [Next chapter](18-selective-disclosure.md)
