using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.IdentityModel.Tokens;
using Npgsql;
using System.Security.Cryptography.X509Certificates;
using Sinew;
using ServiceMind.Demo.ServiceDesk;

namespace ServiceMind.Demo;

internal sealed class ProductionProfile(IConfiguration config, bool integration)
{
    internal const string Browser = "servicemind-browser";
    internal const string OpenId = "servicemind-entra";
    public bool Integration { get; } = integration;
    public string Role { get; } = config["ServiceMind:Role"] ?? "web";

    public NpgsqlDataSource Database()
    {
        var connection = new NpgsqlConnectionStringBuilder(Required(config.GetConnectionString("ServiceMind"),
            "ConnectionStrings:ServiceMind")) { ApplicationName = $"servicemind-{Role}" };
        if (!Integration && connection.SslMode != SslMode.VerifyFull)
            throw new InvalidOperationException("Use SSL Mode=VerifyFull and a trusted PostgreSQL CA in production.");
        if (!connection.ShouldSerialize("Maximum Pool Size"))
            connection.MaxPoolSize = Role == "web" ? 12 : 6;
        return new NpgsqlDataSourceBuilder(connection.ConnectionString).Build();
    }

    public ProductionIdentity ConfigureIdentity(IServiceCollection services)
    {
        var tenant = RequiredGuid(config["Identity:TenantId"], "Identity:TenantId");
        var audience = Required(config["Identity:Audience"], "Identity:Audience");
        var reviewer = RequiredGuid(config["Identity:ReviewerObjectId"], "Identity:ReviewerObjectId");
        var assistant = config["Identity:AssistantObjectId"] is { Length: > 0 } client
            ? RequiredGuid(client, "Identity:AssistantObjectId") : null;
        var issuer = Integration
            ? Required(config["Identity:Issuer"], "Identity:Issuer")
            : $"https://login.microsoftonline.com/{tenant}/v2.0";
        var clientId = config["Identity:BrowserClientId"];
        var browser = !string.IsNullOrWhiteSpace(clientId);
        // A delegated token names the client application holding it (azp or appid). Only these clients speak as the
        // signed-in person. The assistant's client acts for that person as an agent. Every other client is refused.
        var assistantClient = config["Identity:AssistantClientId"] is { Length: > 0 } assistantApp
            ? RequiredGuid(assistantApp, "Identity:AssistantClientId") : null;
        var userClients = new HashSet<string>();
        foreach (var id in (config["Identity:UserClientIds"] ?? "").Split([',', ';'],
                     StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            userClients.Add(RequiredGuid(id, "Identity:UserClientIds"));
        if (browser) userClients.Add(RequiredGuid(clientId, "Identity:BrowserClientId"));
        if (assistantClient is not null && userClients.Contains(assistantClient))
            throw new InvalidOperationException("Identity:AssistantClientId must not also be a user client.");
        var auth = services.AddAuthentication();
        auth.AddJwtBearer(JwtBearerDefaults.AuthenticationScheme, options =>
        {
            options.MapInboundClaims = false;
            options.IncludeErrorDetails = false;
            options.TokenValidationParameters = new TokenValidationParameters
            {
                ValidateIssuer = true, ValidIssuer = issuer,
                ValidateAudience = true, ValidAudience = audience,
                ValidateLifetime = true, RequireExpirationTime = true,
                RequireSignedTokens = true, ValidateIssuerSigningKey = true,
                ClockSkew = TimeSpan.FromSeconds(30),
                ValidAlgorithms = [SecurityAlgorithms.RsaSha256]
            };
            if (Integration)
                options.TokenValidationParameters.IssuerSigningKey = new X509SecurityKey(
                    X509CertificateLoader.LoadCertificateFromFile(
                        Required(config["Identity:IntegrationCertificate"], "Identity:IntegrationCertificate")));
            else
                options.Authority = issuer;
        });
        if (browser)
        {
            if (Integration)
                throw new InvalidOperationException("The integration profile uses bearer authentication.");
            RequiredGuid(clientId, "Identity:BrowserClientId");
            var publicOrigin = new Uri(Required(config["Identity:PublicOrigin"], "Identity:PublicOrigin"));
            if (publicOrigin.Scheme != "https" || publicOrigin.PathAndQuery != "/" ||
                publicOrigin.UserInfo.Length != 0 || publicOrigin.Fragment.Length != 0)
                throw new InvalidOperationException("Identity:PublicOrigin must be a single HTTPS origin.");
            var keyDirectory = new DirectoryInfo(Required(config["Identity:KeyDirectory"], "Identity:KeyDirectory"));
            services.AddDataProtection().SetApplicationName("ServiceMind").PersistKeysToFileSystem(keyDirectory);
            auth.AddCookie(Browser, options =>
            {
                options.Cookie.Name = "__Host-servicemind";
                options.Cookie.HttpOnly = true;
                options.Cookie.Path = "/";
                options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
                options.Cookie.SameSite = SameSiteMode.Lax;
                options.SlidingExpiration = false;
                options.ExpireTimeSpan = TimeSpan.FromMinutes(30);
            });
            auth.AddOpenIdConnect(OpenId, options =>
            {
                options.SignInScheme = Browser;
                options.Authority = issuer;
                options.ClientId = clientId;
                options.ClientSecret = Required(config["Identity:BrowserClientSecret"], "Identity:BrowserClientSecret");
                options.ResponseType = "code";
                options.UsePkce = true;
                options.MapInboundClaims = false;
                options.SaveTokens = false;
                options.Events.OnRedirectToIdentityProvider = context =>
                {
                    context.ProtocolMessage.RedirectUri = new Uri(publicOrigin, options.CallbackPath.Value!).AbsoluteUri;
                    return Task.CompletedTask;
                };
                options.Events.OnRedirectToIdentityProviderForSignOut = context =>
                {
                    context.ProtocolMessage.PostLogoutRedirectUri =
                        new Uri(publicOrigin, options.SignedOutCallbackPath.Value!).AbsoluteUri;
                    return Task.CompletedTask;
                };
            });
            services.AddAntiforgery(options =>
            {
                options.HeaderName = "X-CSRF-Token";
                options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
            });
        }
        return new(tenant, reviewer, assistant, browser, assistantClient, userClients);
    }

    private static string RequiredGuid(string? value, string name) => Guid.TryParse(value, out var id)
        ? id.ToString() : throw new InvalidOperationException($"Configure {name} as an object identifier.");

    internal static string Required(string? value, string name) => !string.IsNullOrWhiteSpace(value)
        ? value : throw new InvalidOperationException($"Configure {name}.");
}

internal sealed record ProductionIdentity(string Tenant, string Reviewer, string? Assistant, bool BrowserEnabled,
    string? AssistantClient, IReadOnlySet<string> UserClients)
{
    public async Task<(DemoActor? Actor, bool Cookie)> Authenticate(HttpContext http)
    {
        var hasAuthHeader = http.Request.Headers.Authorization.Count > 0;
        var cookie = !hasAuthHeader && BrowserEnabled;
        var result = await http.AuthenticateAsync(cookie ? ProductionProfile.Browser : JwtBearerDefaults.AuthenticationScheme);
        var principal = result.Principal;
        if (!result.Succeeded || principal is null || principal.FindFirst("tid")?.Value != Tenant
            || !Guid.TryParse(principal.FindFirst("oid")?.Value, out var objectId))
            return (null, cookie);

        var roles = principal.FindAll("roles").Select(claim => claim.Value).ToArray();
        var userId = objectId.ToString();
        var name = principal.FindFirst("name")?.Value;
        var scopes = principal.FindFirst("scp")?.Value.Split(' ', StringSplitOptions.RemoveEmptyEntries) ?? [];
        if (!cookie && scopes.Length == 0)
        {
            if (userId == Assistant && roles.Contains("ServiceMind.Assistant"))
                return (new(CallerKind.Agent, Tenant, null, "assistant", Roles: roles, ReviewerId: Reviewer), false);
            if (roles.Any(role=>role is "ServiceMind.Monitoring.Vpn" or "ServiceMind.Monitoring.Payroll"))
                return (new(CallerKind.Workload,Tenant,userId,"monitoring",Roles:roles,ReviewerId:Reviewer),false);
            if (roles.Any(role=>role is "ServiceMind.Discovery.Vpn" or "ServiceMind.Discovery.Payroll"))
                return (new(CallerKind.Workload,Tenant,userId,"discovery",Roles:roles,ReviewerId:Reviewer),false);
            if (roles.Contains("ServiceMind.TrainingVerifier"))
                return (new(CallerKind.Workload, Tenant, userId, "training-verifier",
                    Roles: roles, ReviewerId: Reviewer), false);
            return (null, false);
        }

        if (!cookie && !scopes.Contains("ServiceMind.Access")) return (null, false);
        if (!cookie)
        {
            var client = Guid.TryParse(principal.FindFirst("azp")?.Value ?? principal.FindFirst("appid")?.Value, out var app)
                ? app.ToString() : null;
            if (client is not null && client == AssistantClient)
                return (new(CallerKind.Agent, Tenant, null, "assistant", ActingFor: userId,
                    Roles: ["ServiceMind.Assistant"], ReviewerId: Reviewer), false);
            if (client is null || !UserClients.Contains(client)) return (null, false);
        }
        if (!roles.Any(role => DeskAccess.IsQueueRole(role) || role is "ServiceMind.Employee" or "ServiceMind.Contractor" or
                "ServiceMind.Reviewer" or "ServiceMind.Operator" or "ServiceMind.KnowledgePublisher" or "ServiceMind.TrainingVerifier" or "ServiceMind.ChangeReviewer" or
                "ServiceMind.MajorCommander" or "ServiceMind.RecoveryReviewer" or "ServiceMind.AnalyticsViewer" or "ServiceMind.SlaManager" or "ServiceMind.RemediationOperator" or "ServiceMind.RemediationReviewer" or "ServiceMind.InventoryManager" or "ServiceMind.AutomationManager" or "ServiceMind.AutomationReviewer"))
            return (null, cookie);
        return (new(CallerKind.User, Tenant, userId, Roles: roles, ReviewerId: Reviewer, DisplayName: name), cookie);
    }
}
