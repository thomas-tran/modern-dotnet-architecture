#:property PublishAot=false
#:package SdJwt.Net@1.0.10

using System.IdentityModel.Tokens.Jwt;
using System.Security.Cryptography;
using Microsoft.IdentityModel.Tokens;
using SdJwt.Net.Holder;
using SdJwt.Net.Issuer;

using var issuer = ECDsa.Create();
issuer.ImportFromPem(await File.ReadAllTextAsync(args[0]));
using var holder = ECDsa.Create(ECCurve.NamedCurves.nistP256);
using var publicHolder = ECDsa.Create(holder.ExportParameters(false));
var holderKey = new ECDsaSecurityKey(holder);
var holderPublic = JsonWebKeyConverter.ConvertFromSecurityKey(new ECDsaSecurityKey(publicHolder));
var now = DateTimeOffset.UtcNow;
var expired = args.Length > 3 && args[3] == "expired";
var payload = new JwtPayload
{
    ["iss"] = "https://training.integration.example", ["sub"] = args[1],
    ["iat"] = (expired ? now.AddMinutes(-10) : now).ToUnixTimeSeconds(),
    ["exp"] = (expired ? now.AddMinutes(-1) : now.AddMinutes(8)).ToUnixTimeSeconds(),
    ["course"] = "inventory-safe-development", ["trainingPassed"] = true, ["score"] = 93
};
var issue = new SdIssuer(new ECDsaSecurityKey(issuer) { KeyId = "integration-issuer" }, SecurityAlgorithms.EcdsaSha256);
var issued = issue.Issue(payload, new SdIssuanceOptions
{
    DisclosureStructure = new { trainingPassed = true, score = true }
}, holderPublic);
var proof = new JwtPayload
{
    ["aud"] = "https://servicemind.integration.example/evidence", ["nonce"] = args[2],
    ["iat"] = now.ToUnixTimeSeconds(), ["exp"] = now.AddMinutes(1).ToUnixTimeSeconds()
};
Console.WriteLine(new SdJwtHolder(issued.Issuance).CreatePresentation(
    disclosure => disclosure.ClaimName == "trainingPassed", proof, holderKey, SecurityAlgorithms.EcdsaSha256));
