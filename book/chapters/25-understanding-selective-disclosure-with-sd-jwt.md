# Chapter 25. Understanding selective disclosure with SD-JWT

Imagine a review screen with three fields from Daniel’s training provider. The course is Inventory development, the result is Passed and the score is 93. Cross out every field Priya could lose and still decide whether Daniel completed the required course. Then ask a harder question. If ServiceMind received all three fields before drawing that screen, who already knows the score?

The verifier does. Hiding a column at the last step leaves the mark in the incoming record. Daniel needs to be able to show completion while the score stays with him and the issuer. ServiceMind will also need to establish who issued the evidence, whom it concerns and when it is valid.

A **JSON Web Token**, or **JWT**, carries claims in a compact representation. An issuer-signed token protects the integrity of its signed material. Its usual encoded payload is readable by a party who receives it. Encoding is not secrecy.

**Selective Disclosure JWT**, or **SD-JWT**, separates selected claim values into **disclosures**. The issuer signs material containing their **digests**, and the holder chooses which disclosures to present. The verifier checks the relationship under the protocol and its trust policy. This mechanism is specified in RFC 9901. [SD-JWT standard](https://www.rfc-editor.org/rfc/rfc9901.html)

We will use that relationship to withhold Daniel's score, then carry the selected presentation into the .NET verification lesson in Chapter 26.

## Decide which assertion the application needs

Before reviewing Daniel’s database request (R84), the Requests module needs to know whether he completed the required Inventory course and whether that evidence is still valid. The training provider can attest to completion while Daniel keeps his exam score private.

Define the credential agreement.

| Claim | Meaning agreed with the issuer | Needed by ServiceMind |
| --- | --- | --- |
| course | Identifier for the accepted training programme | Yes |
| trainingPassed | The issuer attests that the course was completed successfully | Yes |
| validity | Interval during which the assertion may satisfy the adopted policy | Yes |
| score | The examination mark retained by the issuer | No |
| issuer and holder-key material | Protocol evidence for source and presentation checks | Required according to the verification profile |

A hidden score cannot be used by ServiceMind to calculate a threshold. The issuer must attest to the completion fact ServiceMind accepts. If the application actually needs an independently evaluated threshold, the parties need a different agreed assertion or proof mechanism.

The simpler directory and partner-API options in Chapter 24 remain valid. Selective disclosure earns its place here because the holder has portable evidence and can reduce the values shared with this verifier.

## Separate encoding, hashing and signing

**Encoding** changes representation. Base64url turns bytes into characters suitable for compact token components and can be reversed.

**Hashing** computes a digest from input. Comparing it with a trusted expected digest can detect a changed input. It cannot establish the authority of an attacker-supplied expectation.

A **digital signature** relates signed bytes to a signing key under a chosen algorithm. The verifier must still accept that key for the issuer and purpose. Mathematical validity from an unknown training company is insufficient.

A signature uses a **key pair**. The signer keeps its private key secret; the verifier uses the corresponding public key. An accepted public key lets the verifier check signatures without possessing the signing secret. Issuer and holder use separate pairs because they make different statements.

SD-JWT uses those mechanisms together. A selected disclosure is encoded. Its digest is associated with the issuer-signed material. The verifier validates the issuer relationship and checks the received disclosures before using reconstructed claims.

A random **salt** contributes unpredictability to a disclosure. A mark has few possible values, so hashing that mark alone could permit guessing. The real issuer must follow the protocol's construction requirements. The fixed salt in the next calculation exists only to make the illustration repeatable.

## Follow the information between three participants

The **issuer** signs training assertions. The **holder** receives the issuance and controls what it presents. The **verifier** evaluates the received presentation for its own relying decision.

```mermaid
flowchart TB
    accTitle: Figure 25.1
    accDescr: The training provider issues the credential and disclosures to Daniel. Daniel presents completion and the required holder proof to ServiceMind. The verifier passes the minimal verified outcome to the Requests policy.
    Issuer[Training provider as issuer] -->|Full issuance and disclosures| Holder[Daniel as holder]
    Holder -->|Selected completion and required proof| Verifier[ServiceMind verifier]
    Verifier -->|Minimal verified outcome| Policy[Requests evidence policy]
    class Issuer external
    class Holder person
```

*Figure 25.1. Selection happens before transmission. Requests receives a verification outcome suited to its decision, rather than a copy of every training value.*

The issuer decides which claims can be selectively disclosed. Daniel cannot hide a score placed in an always-visible field simply by removing it from a wallet screen.

The .NET lesson will issue course and validity metadata with selectively disclosable completion and score. The holder chooses completion only. That is a particular credential design for the example, not a universal training schema.

Selective disclosure also does not make the presentation anonymous. Issuer information, a holder key and repeatedly visible material may permit correlation. Record any identity association the application actually collects.

## Calculate one disclosure relationship

Take just one assertion, trainingPassed. Keep its name and demonstration salt fixed, flip the value from true to false, and predict what a verifier comparing the result to the original digest should see. The C# calculation below makes that one relationship visible. Its fixed salt is for repeatability. Chapter 26 uses the issuer library for actual issuance and verifies the signed material that makes the expected digest trustworthy. Run the complete source from the companion project.

```csharp
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace ServiceMind.Lessons;

internal static class DisclosureLesson
{
    private static string Base64Url(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private static string Encode(bool passed) =>
        Base64Url(JsonSerializer.SerializeToUtf8Bytes(
            new object[] { "fixed-lesson-salt", "trainingPassed", passed }));

    private static string Digest(string encoded) =>
        Base64Url(SHA256.HashData(Encoding.ASCII.GetBytes(encoded)));

    public static void Run()
    {
        var disclosed = Encode(true);
        var committedDigest = Digest(disclosed);
        Check.That(Digest(disclosed) == committedDigest, "Original disclosure did not match.");
        Check.That(Digest(Encode(false)) != committedDigest,
            "Changed value matched the commitment.");
        Console.WriteLine("Original disclosure matches its digest; changed value does not.");
    }
}
```

Run from the companion repository root.

```powershell
dotnet run -c Release --project src/ServiceMind.Lessons -- disclosure
```

Expect `Original disclosure matches its digest; changed value does not.` The first assertion succeeds because the exact encoded disclosure matches the expected digest. The changed Boolean produces a different encoded value and digest.

Read the calculation carefully.

1. **Represent the object disclosure.** The fixture contains salt, claim name and value in a JSON array.
2. **Encode those bytes.** JsonSerializer emits UTF-8 JSON bytes. Base64Url removes padding and substitutes the URL-safe alphabet.
3. **Hash the encoded disclosure.** The example does not hash the decoded claim value alone.
4. **Compare the received value.** Recomputing the digest establishes the same encoded input.
5. **Change the claim.** Replacing true with false breaks that relationship.

Now let an attacker supply both the changed disclosure and its new expected digest. The calculation would match. What prevents that attack in the real presentation is the integrity of the issuer-signed material that contains the accepted digest. This is why the lesson cannot stand in for credential verification.

## Inspect the actual presentation

Use a distinctive synthetic score in the real issuance. Inspect both the signed payload and selected disclosures. Searching compact text for “93” is inadequate because encoded values may contain no readable occurrence.

The expected comparison is concrete.

| Inspection | Full issuance held by Daniel | Presentation received by ServiceMind |
| --- | --- | --- |
| Required course | Available | Available |
| trainingPassed | Available through its disclosure | Selected and reconstructed after verification |
| score | Available through its disclosure | Not selected and absent from reconstructed claims |
| Validity and protocol material | Available | Present as required for the checks |

Keep the issuance out of the verifier's request unless the protocol requires it. If the application receives every disclosure and merely hides the score in its UI, it has already collected the score.

Inspect later copies too. A correctly minimal presentation can still be copied into routine logs, traces, prompts or an approval event. The application should retain a minimal evidence result and enough protected metadata to explain its decision.

## Prepare the verifier's separate questions

A **presentation** is the holder's selected material for a particular verifier interaction. **Holder binding** associates that presentation with control of the designated holder key. Core SD-JWT makes key binding an option for the relying design. ServiceMind requires it for this exercise.

A fresh **challenge**, also called a nonce, ties the interaction to a server expectation. An **audience** identifies the intended recipient. These controls complement issuer and disclosure checks. None independently maps a key holder to Daniel's signed-in account.

```mermaid
sequenceDiagram
    accTitle: Figure 25.2
    accDescr: The issuer gives Daniel training assertions and disclosure material. ServiceMind asks for completion in a fresh session. Daniel selects completion and withholds his score. ServiceMind verifies origin, integrity, presentation context and the holder's association with the account and case.
    participant I as Training issuer
    participant H as Daniel's holder
    participant V as ServiceMind
    I->>H: Issue course assertions and disclosure material
    V->>H: Request completion for a fresh session
    H->>H: Select completion, withhold score
    H->>V: Present selected material and required holder proof
    V->>V: Verify source, integrity and presentation context
    V->>V: Associate holder with account and case
    V-->>H: Accepted evidence or classified rejection
```

*Figure 25.2. A selected claim is the start of the verification path. The verifier must also establish presentation context and the application relationship.*

The library boundary belongs here. Use the core SdJwt.Net package for issuance, presentation and protocol verification. Credential formats, exchange protocols and preview agent-delegation packages have different scopes. They are not prerequisites merely because they share a repository. [Core library documentation](https://github.com/openwallet-foundation-labs/sd-jwt-dotnet/blob/main/src/SdJwt.Net/README.md)

**Alternatives.** Two specifications build on this core. SD-JWT VC adds a credential type claim, `vct`, and the `dc+sd-jwt` header type, so issuers, wallets and verifiers agree what a credential means. As of December 2026, the IETF has approved it, but it is still in the RFC Editor queue and is not yet an RFC. OpenID for Verifiable Presentations (OpenID4VP) 1.0 has been a final OpenID Foundation specification since July 2025. Its request carries a query and a nonce, and the key-binding JWT returns that nonce, normally with the verifier's client identifier as `aud`. ServiceMind implements neither. It uses a bare RFC 9901 credential and its own challenge, because one issuer and one verifier agreed them. Adopt both when Daniel's wallet must serve verifiers you do not control. [SD-JWT VC status](https://datatracker.ietf.org/doc/draft-ietf-oauth-sd-jwt-vc/) · [OpenID4VP 1.0](https://openid.net/specs/openid-4-verifiable-presentations-1_0.html)

### Exercise the disclosure decision

An issuer offers only a signed score and course name. Daniel hides the score. Can ServiceMind conclude that he passed? It has no visible completion assertion and cannot derive one from the withheld value. Agree a completion claim with the issuer before presenting the design as useful.

Then imagine the score is always visible in the signed payload. Omitting its disclosure cannot remove a field that was never selectively issued. Inspect the bytes and adjust issuance, rather than relying on a screen label.

## Run, expect, break

**Run.** From the repository root, run the disclosure lesson listed earlier in this chapter.

```powershell
dotnet run -c Release --project src/ServiceMind.Lessons -- disclosure
```

**Expect.** One line: `Original disclosure matches its digest; changed value does not.`

**Break.** Play the attacker described after the listing. In `src/ServiceMind.Lessons/DisclosureLesson.cs`, change `var committedDigest = Digest(disclosed);` to `var committedDigest = Digest(Encode(false));`, so the expected digest now comes from the changed disclosure. Run `dotnet run -c Release --project src/ServiceMind.Lessons -- disclosure`, which rebuilds the project. It prints `LessonFailure: Original disclosure did not match.` and exits with code 1. Whoever supplies the expected digest decides which disclosure passes, and here Daniel's genuine completion is the one refused. Only the issuer's signature over the digest, which Chapter 26 verifies, tells ServiceMind which expectation to trust. Restore the line afterwards.

The next chapter uses a pinned .NET package to issue the agreed synthetic credential, select completion, verify the presentation and reject three invalid variants. Only then will we save the evidence for R84.

[Book contents](../CONTENTS.md) · [Previous chapter](24-designing-identity-and-authorisation-boundaries.md) · [Next chapter](26-verifying-contractor-credentials.md)
