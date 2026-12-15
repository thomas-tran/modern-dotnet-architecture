using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.IdentityModel.Tokens;
using SdJwt.Net.Holder;
using SdJwt.Net.Issuer;
using SdJwt.Net.Verifier;

namespace ServiceMind.Demo;

internal sealed class CredentialLab(DemoStore store)
{
    private const string Issuer = "https://training.example";
    private const string Audience = "https://servicemind.example/demo/evidence";
    private const string Course = "inventory-safe-development";
    private readonly ECParameters issuerKey = NewIssuerKey();

    internal DemoReply Present(DemoActor actor, string id, string nonce)
    {
        var challenge = store.PendingChallenge(actor, id, nonce);
        if (challenge is null)
            return DemoReply.Reject(409, "Request a fresh challenge as Daniel on the current plan.");
        using var signer = ECDsa.Create(issuerKey);
        using var holder = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        using var holderPublic = ECDsa.Create(holder.ExportParameters(false));
        return DemoReply.Ok(new
        {
            presentation = CreatePresentation(signer, holder, holderPublic, actor.UserId!, challenge)
        });
    }

    private static string CreatePresentation(ECDsa signer, ECDsa holder, ECDsa holderPublic,
        string account, EvidenceChallenge challenge)
    {
        var signingKey = new ECDsaSecurityKey(signer) { KeyId = "demo-training-key" };
        var holderKey = new ECDsaSecurityKey(holder) { KeyId = "demo-holder-key" };
        var holderJwk = JsonWebKeyConverter.ConvertFromSecurityKey(
            new ECDsaSecurityKey(holderPublic) { KeyId = "demo-holder-key" });
        var time = DateTimeOffset.UtcNow;
        var payload = new JwtPayload
        {
            ["iss"] = Issuer, ["sub"] = account, ["iat"] = time.ToUnixTimeSeconds(),
            ["exp"] = time.AddMinutes(10).ToUnixTimeSeconds(),
            ["course"] = Course, ["trainingPassed"] = true, ["score"] = 93
        };
        var issuer = new SdIssuer(signingKey, SecurityAlgorithms.EcdsaSha256);
        var issued = issuer.Issue(payload, new SdIssuanceOptions
        {
            DisclosureStructure = new { trainingPassed = true, score = true }
        }, holderJwk);
        var proof = new JwtPayload
        {
            ["aud"] = Audience, ["nonce"] = challenge.Nonce, ["iat"] = time.ToUnixTimeSeconds(),
            ["exp"] = challenge.ExpiresAt
        };
        return new SdJwtHolder(issued.Issuance).CreatePresentation(
            disclosure => disclosure.ClaimName == "trainingPassed",
            proof, holderKey, SecurityAlgorithms.EcdsaSha256);
    }

    internal async Task<DemoReply> Accept(DemoActor actor, string id, EvidenceInput input)
    {
        if (input.Presentation is not { Length: > 0 and <= 16000 })
            return DemoReply.Reject(400, "Provide a bounded SD-JWT presentation.");
        var challenge = store.PendingChallenge(actor, id, input.Nonce);
        if (challenge is null)
            return DemoReply.Reject(409, "The challenge was not issued for this revision, expired or was already used.");

        try
        {
            using var signer = ECDsa.Create(issuerKey);
            using var publicKey = ECDsa.Create(signer.ExportParameters(false));
            var key = new ECDsaSecurityKey(publicKey) { KeyId = "demo-training-key" };
            var verifier = new SdVerifier(token => token.Issuer == Issuer
                ? Task.FromResult<SecurityKey>(key)
                : Task.FromException<SecurityKey>(new SecurityTokenInvalidIssuerException("Untrusted lab issuer.")));
            var credentialPolicy = new TokenValidationParameters
            {
                ValidateIssuer = true, ValidIssuer = Issuer, ValidateAudience = false,
                ValidateLifetime = true, RequireExpirationTime = true, ClockSkew = TimeSpan.Zero,
                ValidAlgorithms = [SecurityAlgorithms.EcdsaSha256]
            };
            var bindingPolicy = new TokenValidationParameters
            {
                ValidateIssuer = false, ValidateAudience = true, ValidAudience = Audience,
                ValidateLifetime = true, RequireExpirationTime = true, ClockSkew = TimeSpan.Zero,
                ValidAlgorithms = [SecurityAlgorithms.EcdsaSha256]
            };

            var result = await verifier.VerifyAsync(input.Presentation, credentialPolicy, bindingPolicy, challenge.Nonce);
            var claims = result.ClaimsPrincipal;
            if (!result.KeyBindingVerified ||
                !claims.HasClaim(c => c.Type is "sub" or ClaimTypes.NameIdentifier && c.Value == actor.UserId) ||
                !claims.HasClaim("course", Course) ||
                !claims.HasClaim(c => c.Type == "trainingPassed" &&
                    c.Value.Equals("true", StringComparison.OrdinalIgnoreCase)) ||
                claims.HasClaim(c => c.Type == "score"))
                return DemoReply.Reject(422, "The proof did not meet the account and minimum-disclosure policy.");

            var signedToken = new JwtSecurityToken(input.Presentation.Split('~', 2)[0]);
            var expires = new DateTimeOffset(signedToken.ValidTo, TimeSpan.Zero).ToUnixTimeSeconds();
            return store.AcceptEvidence(actor, id, challenge.Nonce, expires);
        }
        catch (Exception error) when (error is SecurityTokenException or ArgumentException or FormatException
            or InvalidOperationException or System.Text.Json.JsonException)
        {
            return DemoReply.Reject(422, "The presentation did not verify.");
        }
    }

    private static ECParameters NewIssuerKey()
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        return key.ExportParameters(true);
    }
}
