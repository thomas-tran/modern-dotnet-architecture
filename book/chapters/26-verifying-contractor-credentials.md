# Chapter 26. Verifying contractor credentials

**Verification** checks whether received evidence satisfies protocol and application requirements. **Holder binding** associates a presentation with control of a key identified by the credential. A **nonce** is a fresh challenge used to bind a response to an intended interaction. An **audience** identifies the intended verifier.

A valid training assertion copied from another session is insufficient for ServiceMind. The verifier needs to establish the accepted issuer, integrity, intended presentation context and association with the signed-in contractor. This chapter specifies those checks before the future library integration.

## Separate protocol and application questions

Protocol verification asks whether the signature and disclosures are valid, whether required key binding proves control of the expected key, and whether the proof covers the selected presentation under the expected challenge and audience.

Application verification asks whether that issuer and course are accepted, whether the subject corresponds to Daniel's account, whether the case revision still matches and whether the evidence remains timely.

RFC 9901 permits optional key binding. The ServiceMind exercise chooses to require it. That requirement is part of this verifier's policy. It is not a claim that every SD-JWT presentation universally requires the same profile. [Key binding and verification](https://www.rfc-editor.org/rfc/rfc9901.html#section-7.3)

## Store the expected context on the server

A challenge record associates a random nonce with authenticated tenant, account, case and revision, expected audience, expiry and unused status. The verifier obtains these expectations from its own record. The token cannot choose its own accepted audience or trusted issuer key.

A request identifier alone is inadequate. A nonce generated for Daniel's revision 2 must not establish evidence for a new revision or another signed-in account. A valid holder proof demonstrates key control. The approved mapping between that holder and the account establishes the business association.

Use a trusted mapping mechanism suited to the issuer relationship. Do not infer it from a display name or an unverified email string. The book's local exercise can seed fictional mappings explicitly.

## Follow the verification sequence

```mermaid
sequenceDiagram
    participant D as Daniel
    participant A as Authenticated endpoint
    participant S as Challenge store
    participant V as Protocol verifier
    D->>A: Request evidence challenge for current case
    A->>S: Save nonce, account, tenant and revision
    A-->>D: Required claims, nonce and audience
    D->>A: Selected presentation and holder proof
    A->>S: Load expected context
    A->>V: Verify using configured trust and expectations
    V-->>A: Verified claims or failure
    A->>S: Consume unused challenge and save evidence atomically
    A-->>D: Evidence accepted for the intended revision
```

*Figure 26.1. Cryptographic checks precede the local guarded write. The write protects one-time acceptance even if two presentations pass cryptographic verification concurrently.*

The key-binding proof covers the presentation through its specified hash. Verify that relationship rather than checking a detached signature alone. Altering which disclosures are presented must invalidate the bound proof under the expected protocol checks.

## Make challenge consumption atomic

Two identical requests can arrive at almost the same time. Both may pass signature checks while the challenge is still unused. A separate read followed by an unconditional update permits two acceptances.

Use a conditional update on unused, unexpired challenge state and expected account, tenant and revision. Insert the evidence receipt in that same transaction. Only one acceptance should commit. A failed evidence insert must leave the challenge usable according to the chosen rollback policy.

The evidence receipt contains the required result, verification time and validity/provenance references. Avoid storing the complete compact presentation in the case merely because it is easy to serialize.

## Walk the negative cases

1. **Verify a correct synthetic presentation.** Require the expected issuer, claims, key proof, account and current revision.
2. **Change the audience.** The verifier must reject a proof intended for another service.
3. **Reuse the nonce.** After successful consumption, the second write must produce no additional accepted evidence.
4. **Change the account.** A different signed-in contractor must not reuse the same valid credential without an approved association.
5. **Edit the case.** A challenge for revision 2 cannot establish evidence for revision 3.
6. **Expire the evidence or challenge.** Use a controllable clock to test the precise boundary.
7. **Race submissions.** Use independent database connections and inspect both challenge and evidence records.

Keep outward error detail consistent with resource visibility. A caller who cannot access the case should not learn its latest revision from a presentation failure.

## Maintain issuer trust over time

Trust configuration identifies accepted issuers, permitted algorithms and key-resolution rules. A token-supplied URL must not cause the verifier to fetch arbitrary trust material without policy. Key rotation needs overlap and retirement behaviour for credentials already in use.

Credential status and revocation policy depend on the chosen profile and issuer agreement. A valid signature at issuance does not establish that a claim remains acceptable forever. Define whether current status must be checked and how outages affect acceptance.

These operational requirements are separate from the core library's ability to parse and verify an SD-JWT. Select the exact package set according to the protocol profile needed, using the project's current maturity and examples. [SD-JWT .NET](https://github.com/openwallet-foundation-labs/sd-jwt-dotnet)

## Diagnose a rejection without weakening validation

A common integration failure is an audience mismatch between the verifier's expected identifier and the value used in the holder proof. Investigate the configured values and challenge record. Do not “fix” it by accepting every audience.

A nonce mismatch can indicate a stale session, a replay or incorrect challenge selection. Expired evidence can indicate clock configuration or simply a genuinely old credential. Preserve classified synthetic diagnostics while keeping production failure responses proportionate.

When key rotation occurs, determine which trusted key set applies to an existing credential. A token's claimed issuer is an input to policy, not permission to fetch any URL embedded in its header.

## Bind the challenge to a purpose

A challenge for verifying training on R42 should not be reusable to change account settings or establish a broader grant. Record the intended operation and requested evidence alongside account and revision.

The presentation channel also matters. Authenticate the application interaction and protect transport according to the deployment's requirements. Holder binding helps with the proof's context, but it does not by itself supply every property of a secure application session.

For the local lab, make the synthetic accounts, trusted keys and expected verifier identifier explicit in setup. That lets a reader reproduce a wrong-account or wrong-audience failure without guessing what trust configuration the example silently assumed.

## Exercise and worked reasoning

Create two synthetic accounts with similar display names and separate holder keys. Present the second account's credential while authenticated as Daniel. Signature and holder proof may both succeed. Application association must still fail.

Then let a valid proof pass immediately before its challenge expires, delaying the write until after expiry. The conditional consumption must evaluate the relevant time at the acceptance boundary. Record the test clock and expected result. Chapter 27 carries that evidence into approval and delayed execution.

[Book contents](../CONTENTS.md) · [Previous chapter](25-understanding-selective-disclosure-with-sd-jwt.md) · [Next chapter](27-integrating-verifiable-evidence-into-business-workflows.md)
