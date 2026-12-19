# Chapter 23. Accepting verifiable evidence from outside your boundary

Imagine a review screen with three fields from Daniel’s training provider. The course is Inventory development, the result is Passed and the score is 93. Cross out every field Priya could lose and still decide whether Daniel completed the required course. Then ask a harder question. If ServiceMind received all three fields before drawing that screen, who already knows the score?

The verifier does. Hiding a column at the last step leaves the mark in the incoming record. The statement also comes from outside ServiceMind's boundary, so the application must decide what it may conclude from evidence it did not issue: who issued it, whether it is intact, whether Daniel presented it for this interaction and whether it is still valid. Even then, the application must associate the holder with Daniel's account before the evidence becomes a fact about Daniel’s database case (R84).

A **JSON Web Token**, or **JWT**, carries claims in a compact representation. An issuer's signature protects the integrity of the signed material, but the encoded payload is readable by anyone who receives it.

**Selective disclosure** lets the holder present chosen issuer-signed claims and withhold the rest. **Selective Disclosure JWT**, or **SD-JWT**, places selected claim values in separate **disclosures**. The issuer signs material containing their **digests**, and the holder chooses which disclosures to present. The verifier checks that relationship under the protocol and its own trust policy. RFC 9901 specifies the mechanism. [SD-JWT standard](https://www.rfc-editor.org/rfc/rfc9901.html)

This chapter uses SD-JWT to withhold Daniel's score, verifies the selected presentation in .NET and then accepts the verified result once for R84 in a local transaction.

## Decide which assertion the application needs

To review R84, the Requests module needs to know whether Daniel completed the required Inventory course and whether that evidence is still valid. It does not need his exam score. Agree the credential with the issuer first.

| Claim | Meaning agreed with the issuer | Needed by ServiceMind |
| --- | --- | --- |
| course | Identifier for the accepted training programme | Yes |
| trainingPassed | The issuer attests that the course was completed successfully | Yes |
| validity | Interval during which the assertion may satisfy the adopted policy | Yes |
| score | The examination mark retained by the issuer | No |
| issuer and holder-key material | Protocol evidence for source and presentation checks | Required according to the verification profile |

ServiceMind cannot apply a threshold to a score it never sees, so the issuer must attest to the completion fact ServiceMind accepts. If an issuer offered only a signed score and course name, Daniel could hide the score, but ServiceMind could then conclude nothing about completion.

The simpler directory and partner-API options in Chapter 21 remain valid. Selective disclosure earns its place because Daniel holds portable evidence and can reduce what this verifier receives.

## Separate encoding, hashing and signing

**Encoding** changes representation. Base64url turns bytes into characters suitable for compact token components, and anyone can reverse it.

**Hashing** computes a digest from input. Comparing it with a trusted expected digest detects a changed input. If an attacker also supplies the expected digest, the comparison proves nothing.

A **digital signature** relates signed bytes to a signing key under a chosen algorithm. The signer keeps the private key of a **key pair** secret, and the verifier checks with the corresponding public key. The verifier must also accept that key for that issuer and purpose, because a valid signature from an unknown training company proves nothing ServiceMind can use.

SD-JWT uses all three. A disclosure is encoded, its digest sits in the issuer-signed material, and the verifier validates the issuer relationship before it uses any claim reconstructed from the received disclosures. Without a random **salt** in each disclosure, a verifier could recover a withheld mark by hashing its few possible values and comparing digests. A real issuer must follow the protocol's construction requirements; the fixed salt in the calculation under "Calculate one disclosure relationship" only makes the illustration repeatable.

## Follow the information between issuer, holder and verifier

The **issuer** signs training assertions. The **holder** receives the issuance and controls what it presents. The **verifier** evaluates what it receives for its own decision. A **presentation** is the holder's selected material for one verifier interaction. Figure 23.1 follows one presentation from issuance to the verifier's decision.

```mermaid
sequenceDiagram
    accTitle: Figure 23.1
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

*Figure 23.1. Selection happens before transmission, so the score never reaches ServiceMind. A selected claim only starts verification; the presentation context and the holder's relationship to the account and case still need checking.*

The issuer decides which claims can be selectively disclosed. If the score sits in an always-visible field of the signed payload, no choice Daniel makes can remove it, because omitting a disclosure cannot withdraw a field that was never selectively issued. Inspect the bytes and adjust issuance instead. The .NET lesson makes completion and score selectively disclosable; that is a design for this example, not a universal training schema.

Selective disclosure does not make the presentation anonymous. Issuer information, a holder key and repeatedly visible material may let parties correlate presentations. Record any identity association the application actually collects.

## Calculate one disclosure relationship

Take one assertion, trainingPassed. Keep its name and demonstration salt fixed, flip the value from true to false, and predict what a verifier comparing the result with the original digest should see.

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

Expect `Original disclosure matches its digest; changed value does not.` The fixture is the JSON array of salt, claim name and value that RFC 9901 uses for an object property. `JsonSerializer` emits its UTF-8 bytes, and `Base64Url` removes padding and substitutes the URL-safe alphabet. The digest covers the encoded disclosure, not the decoded value alone, so replacing true with false changes both encoding and digest.

Now let an attacker supply both the changed disclosure and its new expected digest. The calculation would match. In a real presentation the accepted digest sits in issuer-signed material, so only the issuer's signature tells ServiceMind which expectation to trust.

## Establish the server's expectations first

A verifier should know what it is asking for before it reads the presentation. For R84, ServiceMind creates a challenge tied to the authenticated account, Inventory, the case's current review revision and the purpose of establishing training, and stores the expected recipient, expiry and required proof policy with it. A claim inside a token cannot choose a different trusted issuer, widen the acceptable algorithms or assign itself to another case.

The **challenge**, or **nonce**, is the fresh value ServiceMind expects back for this interaction. The **audience** identifies the intended verifier. **Key binding** requires the holder to prove control of the key the issuer placed in the credential by signing a short key-binding JWT, the **holder proof**, over the presentation. Key binding is optional in RFC 9901, and ServiceMind's policy requires it. These checks establish presentation context and key control, but none maps a key holder to Daniel's signed-in account.

| Gate | Evidence checked | Result needed by the next gate |
| --- | --- | --- |
| Session and case scope | Authenticated account and permitted case | Trusted account, tenant and target revision |
| Issuer and disclosure verification | Accepted key and protocol material | Integrity-checked disclosed claims |
| Holder proof | Designated key, challenge and audience | Presentation for the expected interaction |
| Business association | Enrolled holder/account relationship and accepted course | Evidence suitable for Daniel's case |
| Local acceptance | Current revision, unused challenge and validity | One committed evidence receipt |

The cryptographic verifier sits behind an application adapter, which turns a successful result into trusted evidence facts or a classified failure. Requests then applies its course, account, revision and time policy.

**Alternatives.** Two specifications build on this core. SD-JWT VC adds a credential type claim, `vct`, and the `dc+sd-jwt` header type, so issuers, wallets and verifiers agree what a credential means. At the time of writing, in December 2026, the IETF had approved it but had not published it as an RFC. OpenID for Verifiable Presentations (OpenID4VP) 1.0 has been a final OpenID Foundation specification since July 2025. Its request carries a query and a nonce, and the key-binding JWT returns that nonce, normally with the verifier's client identifier as `aud`. ServiceMind implements neither: it uses a bare RFC 9901 credential and its own challenge, because one issuer and one verifier agreed them. Adopt both when Daniel's wallet must serve verifiers you do not control. [SD-JWT VC status](https://datatracker.ietf.org/doc/draft-ietf-oauth-sd-jwt-vc/) · [OpenID4VP 1.0](https://openid.net/specs/openid-4-verifiable-presentations-1_0.html)

## Run the .NET issuer, holder and verifier

The lesson uses the core SdJwt.Net 1.0.10 package for issuance, presentation and protocol verification, with ephemeral synthetic keys and one process playing issuer, holder and verifier. It does not authenticate a real contractor. [Core library documentation](https://github.com/openwallet-foundation-labs/sd-jwt-dotnet/blob/v1.0.10/src/SdJwt.Net/README.md)

Use the .NET 10 SDK. Save the listing below as `CredentialLesson.cs` in an empty directory outside the repository, and copy the repository's NuGet.Config beside it, as in Chapter 19. The `#:` lines are the SDK directives that Chapter 19 introduced. Here one pins the package, and the other enables the reflection-based JSON serialisation that the package uses on its JIT path. That is not a Native AOT qualification; Chapter 32 returns to the distinction.

The example signs with **ES256**, ECDSA with the P-256 curve and SHA-256. The library performs the cryptography; the application selects the accepted keys and algorithms. [Algorithm definition](https://www.rfc-editor.org/rfc/rfc7518.html#section-3.4)

```csharp
#:package SdJwt.Net@1.0.10
#:property JsonSerializerIsReflectionEnabledByDefault=true
using System.IdentityModel.Tokens.Jwt;
using System.Security.Cryptography;
using System.Text.Json.Nodes;
using Microsoft.IdentityModel.Tokens;
using SdJwt.Net.Holder;
using SdJwt.Net.Issuer;
using SdJwt.Net.Verifier;

const string issuerId = "https://training.example";
const string audience = "https://servicemind.example/evidence";
using var issuerAlgorithm = ECDsa.Create(ECCurve.NamedCurves.nistP256);
using var holderAlgorithm = ECDsa.Create(ECCurve.NamedCurves.nistP256);
using var holderPublicAlgorithm = ECDsa.Create();
holderPublicAlgorithm.ImportParameters(holderAlgorithm.ExportParameters(false));
var issuerKey = new ECDsaSecurityKey(issuerAlgorithm) { KeyId = "training-key" };
var holderKey = new ECDsaSecurityKey(holderAlgorithm) { KeyId = "holder-key" };
var holderPublic = JsonWebKeyConverter.ConvertFromSecurityKey(
    new ECDsaSecurityKey(holderPublicAlgorithm) { KeyId = "holder-key" });
var now = DateTimeOffset.UtcNow;
var nonce = Convert.ToHexString(RandomNumberGenerator.GetBytes(24));
var claims = new JwtPayload
{
    ["iss"] = issuerId,
    ["iat"] = now.ToUnixTimeSeconds(),
    ["exp"] = now.AddMinutes(10).ToUnixTimeSeconds(),
    ["course"] = "inventory-safe-development",
    ["trainingPassed"] = true,
    ["score"] = 93
};
var issuer = new SdIssuer(issuerKey, SecurityAlgorithms.EcdsaSha256);
var issuance = issuer.Issue(claims, new SdIssuanceOptions
{
    DisclosureStructure = new { trainingPassed = true, score = true }
}, holderPublic);
var holder = new SdJwtHolder(issuance.Issuance);
var proof = new JwtPayload
{
    ["aud"] = audience,
    ["nonce"] = nonce,
    ["iat"] = now.ToUnixTimeSeconds(),
    ["exp"] = now.AddMinutes(2).ToUnixTimeSeconds()
};
var presentation = holder.CreatePresentation(
    disclosure => disclosure.ClaimName == "trainingPassed",
    proof, holderKey, SecurityAlgorithms.EcdsaSha256);
var verifier = new SdVerifier(token =>
    Task.FromResult<SecurityKey>(token.Issuer == issuerId
        ? issuerKey : throw new InvalidOperationException("Unaccepted issuer")));
var credentialPolicy = new TokenValidationParameters
{
    ValidateIssuer = true, ValidIssuer = issuerId,
    ValidateAudience = false, ValidateLifetime = true,
    ClockSkew = TimeSpan.Zero,
    ValidAlgorithms = new[] { SecurityAlgorithms.EcdsaSha256 }
};
var proofPolicy = new TokenValidationParameters
{
    ValidateIssuer = false, ValidateAudience = true, ValidAudience = audience,
    ValidateLifetime = true, RequireExpirationTime = true,
    ClockSkew = TimeSpan.Zero,
    ValidAlgorithms = new[] { SecurityAlgorithms.EcdsaSha256 }
};
var result = await verifier.VerifyAsync(
    presentation, credentialPolicy, proofPolicy, nonce);
if (!result.KeyBindingVerified) throw new Exception("Holder proof required.");
if (!result.ClaimsPrincipal.HasClaim(c => c.Type == "course" &&
        c.Value == "inventory-safe-development"))
    throw new Exception("Required course absent.");
if (!result.ClaimsPrincipal.HasClaim(c => c.Type == "trainingPassed" &&
        string.Equals(c.Value, "true", StringComparison.OrdinalIgnoreCase)))
    throw new Exception("Completion assertion absent.");
if (result.ClaimsPrincipal.HasClaim(c => c.Type == "score"))
    throw new Exception("Unnecessary score was disclosed.");
await Reject(() => verifier.VerifyAsync(
    presentation, credentialPolicy, proofPolicy, "another-session"), "wrong challenge");
var wrongAudienceProof = new JwtPayload();
foreach (var claim in proof) wrongAudienceProof[claim.Key] = claim.Value;
wrongAudienceProof["aud"] = "https://another.example";
var wrongAudience = holder.CreatePresentation(
    d => d.ClaimName == "trainingPassed", wrongAudienceProof,
    holderKey, SecurityAlgorithms.EcdsaSha256);
await Reject(() => verifier.VerifyAsync(
    wrongAudience, credentialPolicy, proofPolicy, nonce), "wrong audience");
var parts = presentation.Split('~');
var altered = JsonNode.Parse(Base64UrlEncoder.Decode(parts[1]))!.AsArray();
altered[2] = false;
parts[1] = Base64UrlEncoder.Encode(altered.ToJsonString());
await Reject(() => verifier.VerifyAsync(
    string.Join("~", parts), credentialPolicy, proofPolicy, nonce), "changed disclosure");
Console.WriteLine("Holder proof verified. Score withheld. Three invalid presentations rejected.");

static async Task Reject(Func<Task> action, string name)
{
    try { await action(); }
    catch (SecurityTokenException) { Console.WriteLine($"Rejected {name}."); return; }
    throw new Exception($"Accepted {name}.");
}
```

The proof policy sets `RequireExpirationTime`, so it accepts only a key-binding JWT that carries `exp`. RFC 9901 requires `iat`, `aud`, `nonce` and `sd_hash` there, not `exp`. This holder adds `exp`, so the lesson passes, but a verifier serving other wallets should not demand it. Bound freshness instead with the stored challenge's expiry, the single-use nonce and a short `iat` window. [RFC 9901, key binding JWT](https://www.rfc-editor.org/rfc/rfc9901.html)

Run from the directory containing that file.

```powershell
dotnet run --file CredentialLesson.cs
```

The first run restores the pinned package, so it needs the configured package source. Expect the following outcomes.

```text
Rejected wrong challenge.
Rejected wrong audience.
Rejected changed disclosure.
Holder proof verified. Score withheld. Three invalid presentations rejected.
```

The version is pinned for reproducibility, not as a release recommendation. [Pinned package](https://www.nuget.org/packages/SdJwt.Net/1.0.10)

## Trace what the verification actually establishes

Imagine Daniel sends one presentation to two screens, and only one of them issued the challenge named in its holder proof. The issuer’s signature is identical in both. Follow the code from key creation to the challenge comparison to explain the different outcomes.

1. **Create separate keys.** The issuer signs the assertion and the holder signs the presentation proof, because they make different statements. Only the holder's exported public parameters enter the credential's binding material.
2. **Issue the intended assertions.** Course and validity are visible metadata. Completion and score are selectively disclosable under this example's issuance structure.
3. **Select completion only.** The holder predicate chooses trainingPassed. It does not send the score merely because the verifier promises to ignore it.
4. **Bind the presentation.** The proof includes the expected audience, a fresh random nonce and a short validity interval.
5. **Resolve an accepted issuer key.** The fixture accepts its one configured issuer. A production resolver must not fetch arbitrary attacker-selected keys merely because an unverified issuer string names them.
6. **Validate under an explicit policy.** Credential and proof are checked for algorithm, lifetime and intended recipient, and the result must report successful key binding.
7. **Inspect reconstructed claims.** Required course and completion are present, and a score claim would fail the privacy assertion. Searching the compact text for “93” would prove nothing, because encoded values may contain no readable occurrence.

The credential policy skips the audience check because the issued credential is portable. The holder proof's audience must match ServiceMind. Do not copy the disabled credential audience check into a login-token validator, because the two inputs serve different purposes.

Three negative cases then change one boundary each: the original presentation against a different challenge, a newly signed holder proof with the wrong audience, and an altered completion disclosure that no longer matches a digest the issuer signed. Each must throw rather than print an unexpected result. The listing has no negative case for an untrusted issuer, a missing holder proof or an expired credential. The two policies and the key-binding check cover those cases, and the production verification script presents an expired credential and requires a rejection.

As the gate table showed, the program stops before account association, and a similar display name does not establish it.

## Consume the challenge with the evidence receipt

A **replay** repeats a previously received presentation. A fresh challenge binds a proof to one interaction, but the application must remember whether that challenge was consumed, because two submissions can both pass cryptographic checks before either writes an evidence receipt. Figure 23.2 shows where the challenge is consumed.

```mermaid
sequenceDiagram
    accTitle: Figure 23.2
    accDescr: The evidence adapter receives the presentation, loads the expected challenge and case context, and passes the selected proof to the verifier. On success, the adapter checks course and account association. One guarded transaction consumes the unused challenge and commits the evidence receipt or rejects changed conditions.
    participant D as Daniel
    participant A as Evidence adapter
    participant V as Protocol verifier
    participant R as Requests database
    D->>A: Present selected credential and holder proof
    A->>R: Load expected challenge and current case context
    A->>V: Verify under server-owned expectations
    alt Protocol failure
        V-->>A: Reject classified proof
        A-->>D: Limited rejection
    else Verification succeeds
        V-->>A: Verified claims and proof result
        A->>A: Check course and account association
        A->>R: Begin guarded acceptance
        A->>R: Consume unused challenge and insert receipt
        R-->>A: Commit once or reject current conditions
        A-->>D: Accepted evidence or correction path
    end
```

*Figure 23.2. Protocol checks establish input for the business gate. Only the local guarded transaction establishes one accepted evidence receipt for the intended revision.*

From the companion repository root, run the .NET acceptance model.

```powershell
dotnet run -c Release --project src/ServiceMind.Lessons -- challenge
```

The listing is `src/ServiceMind.Lessons/ChallengeLesson.cs`. It uses the shared SQLite helpers introduced in Chapter 9, begins after cryptographic verification and fixes the case to R84. Its output is `One receipt. Wrong account, expiry, replay and stale revision rejected.`

```csharp
namespace ServiceMind.Lessons;

internal static class ChallengeLesson
{
    public static bool Accept(string path, string nonce, string account,
        int now, bool failReceipt = false)
    {
        using var connection = LabSql.Open(path);
        using var transaction = connection.BeginTransaction(deferred: false);
        var changed = LabSql.Execute(connection, transaction, """
            UPDATE challenges SET used=1
            WHERE nonce=$nonce AND account=$account AND used=0 AND expires>$now
                AND revision=(SELECT revision FROM cases WHERE id='R84')
            """, ("$nonce", nonce), ("$account", account), ("$now", now));
        if (changed != 1) return false;
        if (failReceipt) throw new InterruptedLesson("Synthetic receipt write failure.");
        LabSql.Execute(connection, transaction, "INSERT INTO receipts VALUES ($nonce,'R84')",
            ("$nonce", nonce));
        transaction.Commit();
        return true;
    }

    public static void Run()
    {
        using var lab = new TemporaryLab();
        using (var connection = LabSql.Open(lab.DatabasePath))
            LabSql.Execute(connection, null, """
                CREATE TABLE cases (id TEXT PRIMARY KEY NOT NULL, revision INTEGER NOT NULL);
                INSERT INTO cases VALUES ('R84',2);
                CREATE TABLE challenges (
                    nonce TEXT PRIMARY KEY NOT NULL, account TEXT NOT NULL,
                    revision INTEGER NOT NULL, expires INTEGER NOT NULL, used INTEGER NOT NULL DEFAULT 0);
                INSERT INTO challenges (nonce,account,revision,expires)
                VALUES ('fixture-a','Daniel',2,100),('fixture-b','Daniel',2,100);
                CREATE TABLE receipts (nonce TEXT PRIMARY KEY NOT NULL, case_id TEXT NOT NULL);
                """);
        Check.That(!Accept(lab.DatabasePath, "fixture-a", "DifferentAccount", 99),
            "Wrong account accepted.");
        Check.That(!Accept(lab.DatabasePath, "fixture-a", "Daniel", 100),
            "Expired challenge accepted.");
        Check.Throws<InterruptedLesson>(() => Accept(lab.DatabasePath, "fixture-a", "Daniel",
            99, failReceipt: true));
        using (var connection = LabSql.Open(lab.DatabasePath))
        {
            Check.That(LabSql.Count(connection, "receipts") == 0, "Failed write left a receipt.");
            Check.That(Convert.ToInt32(LabSql.Scalar(connection, null,
                "SELECT used FROM challenges WHERE nonce='fixture-a'")) == 0,
                    "Failure consumed challenge.");
        }
        Check.That(Accept(lab.DatabasePath, "fixture-a", "Daniel", 99),
            "Retry after rollback failed.");
        Check.That(!Accept(lab.DatabasePath, "fixture-a", "Daniel", 99), "Replay accepted.");
        using (var connection = LabSql.Open(lab.DatabasePath))
            LabSql.Execute(connection, null, "UPDATE cases SET revision=3 WHERE id='R84'");
        Check.That(!Accept(lab.DatabasePath, "fixture-b", "Daniel", 99),
            "Stale revision accepted.");
        using (var connection = LabSql.Open(lab.DatabasePath))
        {
            Check.That(LabSql.Count(connection, "receipts") == 1,
                "Expected exactly one receipt.");
            Check.That((string)LabSql.Scalar(connection, null,
                "SELECT nonce FROM receipts")! == "fixture-a",
                "Wrong challenge receipt.");
        }
        Console.WriteLine("One receipt. Wrong account, expiry, replay and stale revision rejected.");
    }
}
```

The row count decides acceptance. A mismatched account or expired challenge changes no row. The forced exception, thrown after consumption and before the receipt is written, rolls the consumption back, so a retry can then succeed once. A replay after success changes no row, and a new case revision invalidates the second challenge.

The model uses relative time instants for repeatability. The real adapter also binds tenant, purpose and expected proof, guards the current case state and protects competing writes on independent connections. It must evaluate the acceptance time after any waits, because a timestamp captured before waiting on a lock cannot show that the challenge is still current.

## Implement the application adapter around the lessons

The production adapter needs an explicit result contract, such as verified issuer, accepted course, holder/account association, valid-until and protocol-policy version, rather than a raw principal that downstream code could mistake for approval authority. Keep the package-specific code small enough to retest on each upgrade.

Persist the minimum receipt that explains the decision. A minimal presentation can still leak through later copies, so keep raw compact tokens, scores and private proof material out of routine logs, traces, approval events and assistant prompts, and protect any diagnostic captures under their own access and retention rules.

Maintain issuer trust, accepted keys and algorithms as reviewed configuration. Key rotation and credential status checking need fixtures for the selected issuer relationship. Treat an unavailable required status source as its own condition. As Chapter 22 showed for grants, a cached allow cannot stand in for a current check.

**Alternatives.** The Token Status List is the IETF mechanism for that status check. The issuer publishes a signed, compressed list of status values. Each credential carries a `status` claim whose `status_list` member gives the `idx` and `uri` of its entry. The verifier fetches the list, validates its signature and reads the entry, where 0 means valid. Because one list covers many credentials, the issuer learns less about which credential a verifier checked. At the time of writing, in December 2026, the IETF had approved the specification and it was in the RFC Editor's final review, but it had not been published as an RFC. ServiceMind does not implement it, because its lesson credentials expire within minutes and `exp` bounds the exposure. Choose a status list when credentials live for months and the issuer must be able to withdraw them early. [Token Status List draft](https://datatracker.ietf.org/doc/draft-ietf-oauth-status-list/)

### Exercise the application relationship

This is a design walkthrough. The challenge lesson's wrong-account check models the first case, and the production verification script requires 422 for a presentation issued to another subject.

Authenticate a second synthetic account and submit Daniel's valid presentation, holder proof included. Protocol verification can succeed, but the holder/account association must fail before receipt acceptance.

Then delay a valid submission until after the challenge expiry. Its earlier signature verification cannot make a later transaction current. Inspect both challenge use and receipt count after each rejection.

## Run, expect, break

**Run.** In the directory that holds `CredentialLesson.cs`, run the credential listing again.

```powershell
dotnet run --file CredentialLesson.cs
```

**Expect.** The four lines shown after the listing, ending with `Holder proof verified. Score withheld. Three invalid presentations rejected.`

**Break.** Change the holder predicate `disclosure => disclosure.ClaimName == "trainingPassed",` to `disclosure => true,` and run again. The program stops before any rejection test with `Unhandled exception. System.Exception: Unnecessary score was disclosed.` The presentation itself verified, because the issuer signed the score's digest too. Signature, challenge and audience checks cannot distinguish over-disclosure from minimum disclosure. Only Daniel's selection keeps the score away from ServiceMind, and only the verifier's explicit claim check notices when it does not. Restore the predicate afterwards.

The verified receipt now makes Daniel's evidence usable for one revision of his database case, within its validity interval. Chapter 24, *Integrating verifiable evidence into business workflows*, asks what happens when that interval ends after approval but before the provider finishes its work.

[Book contents](../CONTENTS.md) · [Previous chapter](22-governing-agent-identity-capabilities-and-human-approval.md) · [Next chapter](24-integrating-verifiable-evidence-into-business-workflows.md)
