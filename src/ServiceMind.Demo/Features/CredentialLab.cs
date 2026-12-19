using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Microsoft.IdentityModel.Tokens;
using SdJwt.Net.Holder;
using SdJwt.Net.Issuer;
using SdJwt.Net.Verifier;
using ServiceMind.Requests;

namespace ServiceMind.Demo;

/// <summary>
/// The host's evidence verifier for Requests: it checks an SD-JWT presentation against the trusted course issuer, the
/// challenge nonce, the holder's account and the minimum-disclosure policy. Requests keeps the challenge and the
/// receipt. In the demo profile the lab also issues a credential and signs Daniel's presentation.
/// </summary>
internal sealed class CredentialLab : IEvidenceVerifier
{
    private const string Course = "inventory-safe-development";
    private static readonly string[] Disclosed = ["course", "trainingPassed"];
    private readonly string issuer;
    private readonly string audience;
    private readonly ECParameters issuerKey;
    private readonly bool synthetic;

    public CredentialLab(IConfiguration config)
    {
        synthetic = (config["ServiceMind:Profile"] ?? "demo") == "demo";
        if (synthetic)
        {
            issuer = "https://training.example";
            audience = "https://servicemind.example/demo/evidence";
            issuerKey = NewIssuerKey();
            return;
        }
        issuer = ProductionProfile.Required(config["Evidence:Issuer"], "Evidence:Issuer");
        audience = ProductionProfile.Required(config["Evidence:Audience"], "Evidence:Audience");
        if (!Uri.TryCreate(issuer, UriKind.Absolute, out var uri) || uri.Scheme != "https")
            throw new InvalidOperationException("Use a trusted HTTPS issuer identifier for training evidence.");
        using var certificate = X509CertificateLoader.LoadCertificateFromFile(
            ProductionProfile.Required(config["Evidence:CertificatePath"], "Evidence:CertificatePath"));
        using var key = certificate.GetECDsaPublicKey()
            ?? throw new InvalidOperationException("Training evidence requires an ECDSA certificate.");
        issuerKey = key.ExportParameters(false);
    }

    /// <summary>The demo holder: a presentation for the open challenge, disclosing only that the course was passed.</summary>
    internal string Present(string account, RequestChallenge challenge)
    {
        if (!synthetic) throw new InvalidOperationException("Only the demo profile issues credentials.");
        using var signer = ECDsa.Create(issuerKey);
        using var holder = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        using var holderPublic = ECDsa.Create(holder.ExportParameters(false));
        return CreatePresentation(signer, holder, holderPublic, account, challenge);
    }

    private string CreatePresentation(ECDsa signer, ECDsa holder, ECDsa holderPublic,
        string account, RequestChallenge challenge)
    {
        var signingKey = new ECDsaSecurityKey(signer) { KeyId = "demo-training-key" };
        var holderKey = new ECDsaSecurityKey(holder) { KeyId = "demo-holder-key" };
        var holderJwk = JsonWebKeyConverter.ConvertFromSecurityKey(
            new ECDsaSecurityKey(holderPublic) { KeyId = "demo-holder-key" });
        var time = DateTimeOffset.UtcNow;
        var payload = new JwtPayload
        {
            ["iss"] = issuer, ["sub"] = account, ["iat"] = time.ToUnixTimeSeconds(),
            ["exp"] = time.AddMinutes(10).ToUnixTimeSeconds(),
            ["course"] = Course, ["trainingPassed"] = true, ["score"] = 93
        };
        var labIssuer = new SdIssuer(signingKey, SecurityAlgorithms.EcdsaSha256);
        var issued = labIssuer.Issue(payload, new SdIssuanceOptions
        {
            DisclosureStructure = new { trainingPassed = true, score = true }
        }, holderJwk);
        var proof = new JwtPayload
        {
            ["aud"] = audience, ["nonce"] = challenge.Nonce, ["iat"] = time.ToUnixTimeSeconds(),
            ["exp"] = challenge.ExpiresAt.ToUnixTimeSeconds()
        };
        return new SdJwtHolder(issued.Issuance).CreatePresentation(
            disclosure => disclosure.ClaimName == "trainingPassed",
            proof, holderKey, SecurityAlgorithms.EcdsaSha256);
    }

    public async ValueTask<EvidenceAssessment> VerifyAsync(EvidencePresentation presentation, CancellationToken ct)
    {
        try
        {
            using var signer = ECDsa.Create(issuerKey);
            using var publicKey = ECDsa.Create(signer.ExportParameters(false));
            var key = new ECDsaSecurityKey(publicKey) { KeyId = "demo-training-key" };
            var verifier = new SdVerifier(token => token.Issuer == issuer
                ? Task.FromResult<SecurityKey>(key)
                : Task.FromException<SecurityKey>(new SecurityTokenInvalidIssuerException("Untrusted training issuer.")));
            var credentialPolicy = new TokenValidationParameters
            {
                ValidateIssuer = true, ValidIssuer = issuer, ValidateAudience = false,
                ValidateLifetime = true, RequireExpirationTime = true, ClockSkew = TimeSpan.Zero,
                ValidAlgorithms = [SecurityAlgorithms.EcdsaSha256]
            };
            var bindingPolicy = new TokenValidationParameters
            {
                ValidateIssuer = false, ValidateAudience = true, ValidAudience = audience,
                ValidateLifetime = true, RequireExpirationTime = true, ClockSkew = TimeSpan.Zero,
                ValidAlgorithms = [SecurityAlgorithms.EcdsaSha256]
            };

            var result = await verifier.VerifyAsync(presentation.Presentation, credentialPolicy, bindingPolicy,
                presentation.Nonce);
            var claims = result.ClaimsPrincipal;
            if (!result.KeyBindingVerified ||
                !claims.HasClaim(c => c.Type is "sub" or ClaimTypes.NameIdentifier && c.Value == presentation.Subject) ||
                !claims.HasClaim("course", Course) ||
                !claims.HasClaim(c => c.Type == "trainingPassed" &&
                    c.Value.Equals("true", StringComparison.OrdinalIgnoreCase)) ||
                claims.HasClaim(c => c.Type == "score"))
                return EvidenceAssessment.Refused;

            var signedToken = new JwtSecurityToken(presentation.Presentation.Split('~', 2)[0]);
            return new EvidenceAssessment(true, Course, Disclosed,
                new DateTimeOffset(signedToken.ValidTo, TimeSpan.Zero));
        }
        catch (Exception error) when (error is SecurityTokenException or ArgumentException or FormatException
            or InvalidOperationException or System.Text.Json.JsonException)
        {
            return EvidenceAssessment.Refused;
        }
    }

    private static ECParameters NewIssuerKey()
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        return key.ExportParameters(true);
    }
}
