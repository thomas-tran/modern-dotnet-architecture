# Chapter 24. Designing identity and authorisation boundaries

**Authentication** establishes an identity. **Authorization** decides whether that identity may perform an operation on a particular resource. A **claim** is an assertion supplied by an identity or evidence source. **Trust** is the application's decision to accept an assertion for a defined purpose.

ServiceMind needs all four concepts. Priya's authenticated account does not establish her assignment to every team. A contractor's valid training credential does not grant approval authority. An agent's delegation does not turn it into a human reviewer.

This chapter explains those boundaries before the token mechanics in Chapters 25 and 26. The current synthetic caller lab supplies a runnable demonstration of declared caller kinds, while production identity integration remains a separate milestone.

## Establish the source of each fact

Identity often crosses several systems. A browser session, an external credential and a workload token can all contain a tenant or subject. Do not merge those fields solely because their names match.

| Fact | Accepted source in the reference design | Purpose |
| --- | --- | --- |
| Signed-in user identity | Verified application authentication | Associate the interaction with an account. |
| Tenant scope | Trusted context and membership policy | Partition resource access. |
| Reviewer assignment | Requests' current local grant | Authorise review of this case. |
| Training completion | Accepted issuer and verified presentation | Satisfy one eligibility condition. |
| Agent scope | Trusted adapter and current grant | Permit a narrow tool action. |

A credential signature can prove that an issuer signed a payload. The verifier still decides whether it trusts that issuer's training programme and how the presented subject maps to the account.

## Apply authorization at the resource boundary

The query should use tenant and case identity together. A globally unique ID can reduce accidental collisions, but it is still a reference. Knowing R42 does not establish a right to read or approve it.

A resource policy may consider owner, team, operation, current state and caller kind. Keep the projection minimal. An assistant explaining status needs less information than an authorised reviewer deciding a case.

```mermaid
sequenceDiagram
    participant C as Caller
    participant A as Authentication adapter
    participant O as Requests operation
    participant D as Scoped store
    C->>A: Present session or workload evidence
    A->>A: Verify and construct caller context
    A->>O: Typed request with fixed caller
    O->>D: Read by trusted tenant and resource
    D-->>O: Permitted facts
    O->>O: Check operation-specific authority
    O-->>C: Limited result or documented denial
```

*Figure 24.1. Authentication precedes resource access. Application policy uses the established context and resource facts, rather than accepting identity from ordinary tool arguments.*

A missing or hidden case can share an outward 404 response when existence is sensitive. Internal audit can retain the reason for diagnosis. Returning the current revision or requester name in the denial would defeat the hidden-resource policy.

## Preserve authority through a write

Authorization evaluated before a write can become stale. Chapter 10 protects the relevant local reviewer grant through commit and uses an expected revision for the case. Those checks cover different mutable facts.

An external directory cannot be locked by the application's local transaction. Define the accepted freshness or authority protocol. A system that needs immediate revocation must include the availability and cache behaviour of that decision path in its operating model.

A read has its own freshness requirements. Cached results must not outlive permission according to an unexamined policy. A cache that only keys by case ID can cross user or tenant boundaries.

## Choose between a directory and portable evidence

For an employee already known to the organisation, a first-party training system can answer whether training is current. An external contractor may hold portable evidence from an accepted issuer.

Selective disclosure is useful when it reduces the information shared while preserving the evidence needed. It adds issuer trust, claim semantics, holder binding and subject association work. A purpose-specific partner endpoint can be simpler when a live relationship already exists.

Daniel's scenario needs a current training assertion. It does not need his examination score or complete personnel record. This gives Chapter 25 a precise reason to introduce SD-JWT.

## Walk the authority review

1. **Name the operation.** Reading status, presenting evidence and approving terms require different permissions.
2. **Identify the actor.** Preserve whether the caller is a person, service or agent.
3. **Resolve the tenant.** Use the trusted membership design rather than arbitrary payload fields.
4. **Obtain the resource facts.** Read only the permitted partition and projection.
5. **Evaluate the relation.** Check ownership, reviewer assignment or evidence association as appropriate.
6. **Guard mutable conditions.** Preserve required facts through the commit boundary.
7. **Record a safe audit outcome.** Keep identities, operation and reason without copying secrets or raw presentations.

The same review applies to a privileged operator. An operator's ability to investigate uncertainty does not necessarily include permission to approve a new allocation.

## Review alternate entry points

An HTTP controller, background consumer and agent tool can all reach application behaviour. Identify which adapter establishes each caller and what the downstream operation trusts.

A policy applied only as a browser filter can be bypassed by an internal tool path that invokes the same write without that filter. Placing declared operation access alongside the typed message helps keep the first guard visible, while resource invariants remain enforced by the owner at the write.

Background messages need their own workload context. A consumer should not deserialize a user object from the payload and treat it as a freshly authenticated session. If the work depends on current user permission, the application must explicitly re-evaluate that requirement.

## Test response minimisation

A correctly denied read can still disclose information through its body, cache behaviour or related list endpoint. Compare a hidden case with a genuinely missing case under the documented public policy. Check status, fields and identifiers.

When a reviewer can read a case but cannot approve it, the UI may offer a precise explanation such as self-approval being disallowed. That is a separate policy choice from hiding a cross-tenant resource. Keep visibility and action permission distinct.

A minimal tool projection is also a useful defence against overcollection. An assistant explaining status rarely needs private reviewer notes, credential contents or provider secrets. Select those fields deliberately before handing data to generation.

## Exercise and worked reasoning

Daniel presents another contractor's valid training credential while signed into his own account. The issuer signature may verify. The account association must still fail.

Then have an assistant acting for Priya call approval. Even if Priya could approve, the agent's caller-kind restriction should deny it. Finally, remove Priya's assignment and repeat a retained-session call. Explain which current authority check observes the change.

These three cases prevent signature verification, delegation and authentication from being treated as interchangeable forms of permission. The next chapter narrows the credential itself to the data Daniel needs to disclose.

[Book contents](../CONTENTS.md) · [Previous chapter](23-governing-agent-identity-capabilities-and-human-approval.md) · [Next chapter](25-understanding-selective-disclosure-with-sd-jwt.md)
