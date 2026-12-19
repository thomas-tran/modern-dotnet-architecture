# Chapter 26. Verifying contractor credentials

Daniel selects the course-completion disclosure and withholds his score. ServiceMind now receives a presentation. Before ServiceMind uses the evidence for Daniel’s database case (R84), its verifier checks who issued it, whether the contents are intact and whether Daniel presented it for this verification session.

Chapter 25 explained why those are separate questions. Here we execute the protocol path in .NET, then connect its result to the application's one-time acceptance transaction.

The .NET lesson uses SdJwt.Net 1.0.10, ephemeral synthetic keys and a single process representing issuer, holder and verifier. The SQLite lesson tests local acceptance after protocol verification. Neither lesson authenticates a real contractor or deploys a complete credential service.

## Establish the server's expectations first

A verifier should know what it is asking for before reading the presentation. ServiceMind creates a challenge associated with the authenticated account, Inventory, R84, its current review revision and the purpose of establishing training.

Store the expected recipient, expiry and required proof policy with that context. A claim inside a token cannot choose a different trusted issuer, widen the acceptable algorithms or assign itself to another case.

| Gate | Evidence checked | Result needed by the next gate |
| --- | --- | --- |
| Session and case scope | Authenticated account and permitted case | Trusted account, tenant and target revision |
| Issuer and disclosure verification | Accepted key and protocol material | Integrity-checked disclosed claims |
| Holder proof | Designated key, challenge and audience | Presentation for the expected interaction |
| Business association | Enrolled holder/account relationship and accepted course | Evidence suitable for Daniel's case |
| Local acceptance | Current revision, unused challenge and validity | One committed evidence receipt |

The cryptographic verifier belongs behind an application adapter. The adapter converts a successful result into trusted evidence facts or a classified failure. Requests applies the course, account, revision and time policy. Parsing a credential is insufficient.

A **nonce** is the fresh challenge value ServiceMind expects back for this interaction. The **audience** identifies the intended verifier. **Holder binding** requires proof made with the holder key designated by the credential. Those checks establish presentation context and key control; the holder/account relationship remains a separate application check.

## Run the .NET issuer, holder and verifier

Use the .NET 10 SDK. Start in the companion repository root and prepare an exercise directory in PowerShell.

```powershell
New-Item -ItemType Directory -Force artifacts/reader-labs/credentials | Out-Null
Copy-Item -LiteralPath NuGet.Config -Destination artifacts/reader-labs/credentials/NuGet.Config
Set-Location artifacts/reader-labs/credentials
```

Save the listing there as `CredentialLesson.cs`. **NuGet** supplies .NET dependency packages; NuGet.Config selects their package sources. Copying this file uses the companion's public source configuration rather than an unrelated machine feed. The lines beginning #: are .NET SDK directives for this file-based program, not ordinary C# statements. Keep both directives.

The example uses **ES256**, the ECDSA signature algorithm with the P-256 curve and SHA-256. The library performs the cryptographic operations; the application selects accepted keys and algorithms. [Algorithm definition](https://www.rfc-editor.org/rfc/rfc7518.html#section-3.4)

The reflection setting is explicit because this particular lesson uses the package's JIT serialisation path. It is not a Native AOT qualification. Chapter 34 returns to that distinction when composing hosts.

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

The proof policy sets `RequireExpirationTime`, so it accepts only a key-binding JWT that carries `exp`. RFC 9901 does not require `exp` there. It requires `iat`, `aud`, `nonce` and `sd_hash`. This holder adds `exp`, so the lesson passes, but a verifier serving other wallets should not demand it. Bound freshness instead with the stored challenge's expiry, the single-use nonce and a short `iat` window. [RFC 9901, key binding JWT](https://www.rfc-editor.org/rfc/rfc9901.html)

Run from the directory containing that file.

```powershell
dotnet run --file CredentialLesson.cs
```

The first run restores the pinned package and needs the configured package source. Expect the following outcomes.

```text
Rejected wrong challenge.
Rejected wrong audience.
Rejected changed disclosure.
Holder proof verified. Score withheld. Three invalid presentations rejected.
```

The programme records no reusable credential or key outside its process. Its example identifiers use reserved example domains. The package version is a reproducible lesson dependency, not a claim that every deployment should use that release indefinitely. [Pinned package](https://www.nuget.org/packages/SdJwt.Net/1.0.10)

## Trace what the verification actually establishes

Imagine Daniel sends the same presentation to two screens. One screen initiated the challenge named in the holder proof. The other has issued a fresh challenge. The issuer’s signature on the course assertion is identical in both submissions. To explain the different outcomes, follow the code from key creation to the comparison against the verifier’s expected challenge. Keep the account question open until the next exercise binds acceptance to R84.

1. **Create separate keys.** The issuer signs the assertion. The holder signs presentation proof. Only the holder's exported public parameters enter the credential binding material.
2. **Issue the intended assertions.** Course and validity are visible metadata. Completion and score are selectively disclosable under this example's issuance structure.
3. **Select completion only.** The holder predicate chooses trainingPassed. It does not send score merely because the verifier promises to ignore it.
4. **Bind the presentation.** The proof includes the expected audience, a fresh random nonce and a short validity interval.
5. **Resolve an accepted issuer key.** The fixture accepts its one configured issuer. A production resolver must not fetch arbitrary attacker-selected keys merely because an unverified issuer string names them.
6. **Validate under an explicit policy.** The credential and proof use the selected algorithm, lifetime and intended recipient checks. The result must report successful key binding.
7. **Inspect reconstructed claims.** Required course and completion are present. A score claim would fail the privacy assertion.

The issuer credential is portable in this example, so its policy does not require a verifier-specific audience. The holder proof does: its audience must match ServiceMind. Both lifetimes are checked, and key-binding success is required explicitly. Do not copy the disabled credential audience check into a login-token validator; these two inputs serve different purposes.

Three negative cases then change one boundary. The original presentation fails a different challenge. A newly signed holder proof fails the wrong audience. An altered completion disclosure fails integrity verification. Each test requires an exception rather than merely printing an unexpected result.

This programme proves its concrete package path and assertions. It does not establish account association: possessing the accepted holder key is not automatically the same as being the signed-in Daniel. The application needs an approved relationship between the holder identity or key and the local account. Do not use similar display names as that relationship.

The API pattern follows the library's issuer, holder and verifier design. Keep its package-specific adapter small enough to retest when upgrading. [Core API and verification](https://github.com/openwallet-foundation-labs/sd-jwt-dotnet/blob/main/src/SdJwt.Net/README.md)

## Consume the challenge with the receipt

A **replay** repeats a previously received presentation. A fresh challenge helps bind a proof to one interaction, but the application must remember whether that challenge was consumed. Two submissions can both pass cryptographic checks before either writes a receipt.

```mermaid
sequenceDiagram
    accTitle: Figure 26.1
    accDescr: The evidence adapter loads the expected challenge and case context and passes the selected proof to the verifier. On success, the adapter checks course and account association. One guarded transaction consumes the unused challenge and commits the receipt or rejects changed conditions.
    participant D as Daniel
    participant A as Evidence adapter
    participant V as Protocol verifier
    participant R as Requests database
    A->>R: Load expected challenge and current case context
    D->>A: Present selected credential and holder proof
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

*Figure 26.1. Protocol checks establish input for the business gate. Only the local guarded transaction establishes one accepted receipt for the intended revision.*

Return to the companion repository root and run the .NET acceptance model.

```powershell
dotnet run -c Release --project src/ServiceMind.Lessons -- challenge
```

The listing is `src/ServiceMind.Lessons/ChallengeLesson.cs`. It uses the shared SQLite helpers introduced in Chapter 10. It begins after cryptographic verification and fixes the case to R84. Its output is `One receipt. Wrong account, expiry, replay and stale revision rejected.`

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

The row-count condition decides acceptance. A mismatched account or expired challenge changes no row. The forced exception rolls back consumption and receipt together. A retry can then succeed once. Replaying after success changes no row. A new case revision invalidates the second challenge.

The model uses relative time instants for repeatability. The real adapter also binds tenant, purpose and expected proof, guards current case state and protects competing writes on independent connections. It must evaluate the adopted acceptance time after relevant waits. A timestamp captured before waiting on a lock cannot establish that the challenge remains current later.

## Implement the application adapter around the lessons

The production adapter needs an explicit result contract, such as verified issuer, accepted course, holder/account association, valid-until and protocol-policy version. Avoid returning a raw principal that downstream code can misinterpret as approval authority.

Persist the minimum receipt needed to explain the decision. Keep raw compact tokens, scores and private proof material out of general approval events and assistant prompts. Protect any diagnostic captures under their own access and retention rules.

Maintain issuer trust as reviewed configuration. Allowed keys and algorithms come from that policy, not the presentation. Key rotation and credential status checking require fixtures for the selected issuer relationship. Treat an unavailable required status source as its own condition rather than silently accepting a cached assertion under a stronger freshness promise.

**Alternatives.** The Token Status List is the IETF mechanism for that status check. The issuer publishes a signed, compressed list of status values. Each credential carries a `status` claim whose `idx` and `uri` locate its entry. The verifier fetches the list, validates its signature and reads the entry: 0 means valid and 1 means invalid. Because one list covers many credentials, the issuer learns less about which credential a verifier checked. As of December 2026, the specification is approved and in the RFC Editor's final review, but it is not yet an RFC. ServiceMind does not implement it. Its lesson credentials expire within minutes, so `exp` bounds the exposure. Choose a status list when credentials live for months and the issuer must be able to withdraw them early. [Token Status List draft](https://datatracker.ietf.org/doc/draft-ietf-oauth-status-list/)

### Exercise the application relationship

Authenticate a second synthetic account and present Daniel's valid holder-bound credential. Protocol verification can succeed. The holder/account association must fail before receipt acceptance.

Then delay a valid submission until after the challenge expiry. Its earlier signature verification cannot make a later transaction current. Inspect both challenge use and receipt count after rejection.

## Run, expect, break

**Run.** In the exercise directory prepared earlier, `artifacts/reader-labs/credentials`, run the credential listing again.

```powershell
dotnet run --file CredentialLesson.cs
```

**Expect.** The four lines shown after the listing, ending with `Holder proof verified. Score withheld. Three invalid presentations rejected.`

**Break.** Change the holder predicate `disclosure => disclosure.ClaimName == "trainingPassed",` to `disclosure => true,` and run again. The program stops before any rejection test with `Unhandled exception. System.Exception: Unnecessary score was disclosed.` The presentation itself verified, because the issuer signed the score's digest too. Signature, challenge and audience checks cannot distinguish over-disclosure from minimum disclosure. Only Daniel's selection keeps the score away from ServiceMind, and only the verifier's explicit claim check notices when it does not.

The verified receipt is now usable for a specified case, revision and validity interval. Chapter 27 asks what happens when that interval ends after approval but before the provider finishes its work.

[Book contents](../CONTENTS.md) · [Previous chapter](25-understanding-selective-disclosure-with-sd-jwt.md) · [Next chapter](27-integrating-verifiable-evidence-into-business-workflows.md)
