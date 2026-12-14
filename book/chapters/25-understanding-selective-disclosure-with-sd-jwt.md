# Chapter 25. Understanding selective disclosure with SD-JWT

Daniel, an external contractor, needs to show ServiceMind that he completed the required course. His training provider has given him a digital credential with the course record and his examination score. The approver needs to know whether he completed the course. Daniel would prefer to keep the score private.

A **JSON Web Token**, or JWT, carries claims in a compact representation. In a signed JWT, the issuer signs a header and payload so a verifier can detect changes and verify the signing key under its trust policy. The payload is encoded; ordinary decoding can reveal it.

**Selective Disclosure JWT**, or SD-JWT, allows an issuer to make selected claims disclosable through separate pieces called **disclosures**. The holder chooses which disclosures to present. The verifier checks their **digests**, computed fingerprints of the encoded disclosures, against the issuer-signed material. The mechanism is specified in RFC 9901. [SD-JWT standard](https://www.rfc-editor.org/rfc/rfc9901.html)

Daniel presents proof of training while keeping his examination score private. The Python lesson isolates one part of verification by checking whether a disclosed value matches its recorded digest. Chapter 26 explains how that check fits into credential verification.

## Build the mechanism from encoding, hashing and signing

**Encoding** changes a representation so it can be carried in a particular format. Base64url encoding is reversible and supplies no secrecy. **Hashing** computes a fixed-size digest from input. A digest can detect a changed input when compared with a trusted expected digest. It does not establish who supplied that expectation.

A **digital signature** binds signed bytes to a signing key under the chosen algorithm. The verifier also needs a policy that trusts the relevant key for the stated issuer and purpose. A mathematically valid signature from an unknown issuer does not establish accepted training.

SD-JWT combines these mechanisms. The issuer signs material containing digests for selectively disclosable values. The holder sends selected encoded disclosures. The verifier computes their digests and checks the relationship to the signed material it has verified. The issuer's signature makes the expected digests meaningful.

The salt in a disclosure makes guessing a hidden small value harder. A score has few possible values compared with arbitrary text. Hashing a score alone could allow an observer to compute every likely digest. Use the protocol's salt requirements and a maintained implementation rather than building an ad hoc credential format from this lesson.

## Understand the three participants

The **issuer** attests to training facts and signs the credential. The **holder** stores the credential and selects a presentation. The **verifier** receives the presentation and decides whether the asserted facts satisfy its policy.

The issuer chooses at issuance which values are selectively disclosable and which remain visible in signed material. A holder cannot hide a score that the issuer placed in an always-visible field by merely omitting it from the UI.

ServiceMind needs course identity, completion and validity. It can omit score and employee number if the credential was constructed accordingly. Always-visible metadata and key-related fields can still permit correlation. Selective disclosure reduces shared values without guaranteeing unlinkability.

```mermaid
flowchart LR
    I[Training issuer] -->|Signed credential and disclosures| H[Daniel as holder]
    H -->|Selected training disclosures and required proof| V[ServiceMind verifier]
    V --> E[Minimal evidence outcome]
    E --> P[Requests eligibility policy]
```

*Figure 25.1. The holder selects before transmission. The verifier receives only the selected claim values plus the protocol material needed for its checks.*

## Follow one selectively disclosable claim

For an object property, a disclosure contains a random salt, claim name and value encoded in the required form. A digest of the encoded disclosure appears in the issuer-signed payload. The verifier computes the digest from the received disclosure and matches it.

Random salt helps prevent guessing a hidden low-entropy value from its digest. Use the library's standard-compliant construction. A tutorial's fixed synthetic salt is suitable only for showing the calculation.

Here is an executable illustration using Python 3's standard library.

```python
import base64
import hashlib
import json

def b64url(data):
    return base64.urlsafe_b64encode(data).rstrip(b"=").decode("ascii")

disclosure = b64url(json.dumps(
    ["synthetic-demonstration-salt", "trainingPassed", True],
    separators=(",", ":")
).encode())
digest = b64url(hashlib.sha256(disclosure.encode("ascii")).digest())
received = disclosure
assert b64url(hashlib.sha256(received.encode("ascii")).digest()) == digest

changed = b64url(json.dumps(
    ["synthetic-demonstration-salt", "trainingPassed", False],
    separators=(",", ":")
).encode())
assert b64url(hashlib.sha256(changed.encode("ascii")).digest()) != digest
print("Original disclosure matches; changed claim produces a different digest.")
```

No JWT signature is created or verified here. A digest supplied by an attacker alongside a changed disclosure would prove nothing. The security relationship comes from matching the digest inside material verified under an accepted issuer signature.

## Inspect what remains visible

Use a synthetic credential with known score and employee-number values. Decode the issuer payload and selected disclosures before asserting that values are absent. Searching raw compact text for the clear score can miss encoded content.

| Information | Issuer knows | ServiceMind should receive |
| --- | --- | --- |
| Course and completion | Yes | Required selected assertions |
| Validity interval | Yes | Required for policy |
| Examination score | Yes | Omitted when selectively issued and not selected |
| Employee number | Yes | Omitted unless required for an agreed association |
| Issuer and proof metadata | Yes | Present as required by the verification profile |

The subject association deserves privacy review too. If account matching requires disclosing a stable identifier, record that collection explicitly. Do not claim that no identifying information was shared merely because the examination score stayed hidden.

## Walk a complete presentation design

```mermaid
sequenceDiagram
    participant I as Issuer
    participant H as Holder
    participant V as ServiceMind
    I->>H: Credential and selectively disclosable values
    V->>H: Required claims and fresh challenge
    H->>H: Choose necessary disclosures
    H->>V: Present selected claims and required key proof
    V->>V: Verify issuer, digests and presentation binding
    V->>V: Apply account and training policy
```

*Figure 25.2. Disclosure selection is only one part of verification. The challenge and binding checks are developed in Chapter 26.*

1. **Specify the relying decision.** ServiceMind needs current approved training for the contractor request.
2. **Choose accepted issuers and course meanings.** Cryptographic validity alone does not establish programme eligibility.
3. **Issue synthetic claims appropriately.** Make unnecessary private values selectively disclosable.
4. **Select required disclosures.** Include only the facts the verifier asks for and the required proof material.
5. **Verify before use.** Check signature, disclosure integrity and binding, then account association and policy.
6. **Retain a minimal outcome.** Store verification time, accepted facts and expiry/provenance needed for review.
7. **Inspect all outputs.** Confirm raw credentials do not leak into events, prompts or ordinary telemetry.

## Use the core library for the right scope

The project's maturity guide distinguishes stable core SD-JWT from specification-tracking and preview components. Use a pinned release and the exact APIs documented for it. AgentTrust experiments should retain their separate qualification. [Library maturity](https://github.com/openwallet-foundation-labs/sd-jwt-dotnet/blob/main/MATURITY.md)

The reference design does not need a complete wallet ecosystem merely to teach a local issuer/holder/verifier exercise. A production wallet or interoperability profile adds requirements that the core digest demonstration does not cover.

## Separate encoding, signing and confidentiality

Base64url encoding is a representation, not encryption. A recipient can decode visible JWT material without a secret. Signing protects integrity under the accepted key; it does not hide the payload.

Selective disclosure changes which claim values the holder transmits. It does not hide values the issuer left visible or values copied into another disclosure. Inspect nested structures as well as top-level fields when demonstrating absence.

The verifier's logs are part of the disclosure path. A UI that hides the score while an HTTP trace records the full credential has not met the stated data-minimisation goal. Use only synthetic known values when inspecting raw presentations in the book.

## Plan issuer and holder responsibilities

The issuer needs correct claim meaning, appropriate selectively disclosable structure and secure key management. The holder needs to select the required disclosures and protect any private binding key. The verifier needs trust configuration and complete validation.

No single role can repair every mistake later. If the issuer exposes a sensitive value in signed visible material, the holder cannot make it private by omitting a separate disclosure. If the verifier accepts arbitrary issuer keys, valid digest matching does not establish accepted evidence.

This division is worth drawing before introducing library APIs. It helps a developer identify whether a failure belongs to issuance, presentation construction, protocol verification or application policy.

## Distinguish disclosure from encryption

Selective disclosure lets the holder omit selected values from a presentation. **Encryption** limits who can read protected content by requiring a decryption key. A signed SD-JWT presentation is not automatically encrypted. Use the appropriate protected transport and storage controls for whatever information is actually disclosed.

The issuer also determines what can be omitted. If the examination score is in an always-visible signed field, ServiceMind receives it with the credential even if the holder hides the score in a wallet screen. Inspect the transmitted representation and decoded content.

Omitting a value does not prove every privacy property. A stable subject identifier or repeated issuer-signed object can support correlation between presentations. The reference claim is narrower and testable. ServiceMind avoids receiving the unnecessary score when the credential structure and selected presentation support that omission.

## Walk the three trust questions

| Question | Evidence involved | Remaining application decision |
| --- | --- | --- |
| Did an accepted issuer sign these assertions? | Signature and configured issuer trust | Is this issuer accepted for this course? |
| Do selected disclosures match the signed digests? | Disclosure encoding and digest checks | Are the required claims present and meaningful? |
| Is this presentation bound as required here? | Holder proof, challenge, audience and presentation hash | Does this holder correspond to the authenticated contractor and case? |

Key binding is optional in the base protocol and required by this example's verifier policy. A holder proof must cover the intended presentation according to the protocol. Merely adding a second signed token does not establish that relationship. [RFC 9901 verification requirements](https://www.rfc-editor.org/rfc/rfc9901.html#section-7)

## Decide where the .NET library belongs

Place the selected SD-JWT implementation behind the verifier boundary. Its output should be verified claims and protocol evidence, or a classified failure. Requests then applies account association, accepted course, timing and revision policy. Avoid letting a parser result flow directly into approval.

The digest lesson helps a reader understand one internal relationship. It deliberately omits issuer signing, holder proof, challenge storage and account association. A production verifier must use the complete selected protocol profile and its qualified library configuration. Chapter 26 specifies those acceptance boundaries.

## Exercise and worked reasoning

Issue the synthetic score as always visible, then omit its disclosure in the presentation. The decoded payload still reveals it. Repeat with the score correctly issued as selectively disclosable. This time absence can be checked at the verifier's actual input.

Finally, present trainingPassed without the score. ServiceMind can rely on the issuer's completion assertion if it accepts its meaning. It cannot independently derive that assertion from a hidden score. Choose which fact the issuer must attest to before claiming the verifier can make the desired decision.

[Book contents](../CONTENTS.md) · [Previous chapter](24-designing-identity-and-authorisation-boundaries.md) · [Next chapter](26-verifying-contractor-credentials.md)
