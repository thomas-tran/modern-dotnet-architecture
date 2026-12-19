using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using Azure.Core;
using Azure.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;
using Npgsql;
using ServiceMind.Requests.Contracts;

namespace ServiceMind.Fulfilment.Providers;

internal sealed class AzureResourceProvider : IResourceProvider, ITrainingCompletionSource, IDisposable
{
    private const string GraphScope = "https://graph.microsoft.com/.default";
    private const string ArmScope = "https://management.azure.com/.default";
    private const string GitHub = "https://api.github.com";
    private const string Graph = "https://graph.microsoft.com/v1.0";
    private readonly HttpClient client = new(new SocketsHttpHandler { AllowAutoRedirect = false })
    {
        Timeout = TimeSpan.FromSeconds(12), MaxResponseContentBufferSize = 262144
    };
    private readonly ManagedIdentityCredential azure;
    private readonly IConfiguration config;
    private readonly MoodleConnector moodle;
    private readonly string githubOrg;
    private readonly string githubTeam;
    private readonly string appId;
    private readonly string installation;
    private readonly string githubKeyPath;
    private readonly string directoryGroup;
    private readonly string databaseServer;
    private readonly string databaseAdmin;
    private readonly string workspaceGroup;
    private AccessToken? githubToken;

    public AzureResourceProvider(IConfiguration config)
    {
        this.config = config;
        var identity = config["ServiceMind:ManagedIdentityClientId"];
        azure = new ManagedIdentityCredential(string.IsNullOrWhiteSpace(identity)
            ? ManagedIdentityId.SystemAssigned : ManagedIdentityId.FromUserAssignedClientId(identity));
        githubOrg = Segment(config["GitHub:Organisation"], "GitHub:Organisation");
        githubTeam = Segment(config["GitHub:Team"], "GitHub:Team");
        appId = Segment(config["GitHub:AppId"], "GitHub:AppId");
        installation = Segment(config["GitHub:InstallationId"], "GitHub:InstallationId");
        githubKeyPath = ProviderConfiguration.Required(config["GitHub:PrivateKeyPath"], "GitHub:PrivateKeyPath");
        directoryGroup = ObjectId(config["Directory:ToolsGroupId"]);
        databaseServer = ProviderConfiguration.Required(config["DatabaseTasks:ServerResourceId"], "DatabaseTasks:ServerResourceId");
        if (!Regex.IsMatch(databaseServer,
                @"^/subscriptions/[0-9a-fA-F-]{36}/resourceGroups/[A-Za-z0-9_.()-]+/providers/Microsoft\.DBforPostgreSQL/flexibleServers/[A-Za-z0-9-]+$",
                RegexOptions.CultureInvariant))
            throw new InvalidOperationException("Configure the resource ID of the dedicated PostgreSQL provisioner server.");
        var connection = new NpgsqlConnectionStringBuilder(
            ProviderConfiguration.Required(config.GetConnectionString("ProvisioningPostgreSql"), "ConnectionStrings:ProvisioningPostgreSql"));
        if (connection.SslMode != SslMode.VerifyFull || string.IsNullOrWhiteSpace(connection.Database))
            throw new InvalidOperationException("The provisioner needs a maintenance database and VerifyFull TLS.");
        databaseAdmin = connection.ConnectionString;

        workspaceGroup = ObjectId(config["Directory:WorkspaceGroupId"]);
        if (workspaceGroup == directoryGroup)
            throw new InvalidOperationException("Use distinct Entra groups for collaboration tools and Azure Virtual Desktop.");
        moodle = new MoodleConnector(config);
    }

    public Task<ProviderResult?> Find(TaskWork work, CancellationToken ct) => FindOrProvision(work, create: false, ct);

    public async Task<ProviderResult> Apply(TaskWork work, CancellationToken ct) =>
        await FindOrProvision(work, create: true, ct) ?? throw Pending("Provider acceptance is pending.");

    private Task<ProviderResult?> FindOrProvision(TaskWork work, bool create, CancellationToken ct) => work.Task.Kind switch
    {
        "repository" => GitHubMembership(work, create, ct),
        "tools" => DirectoryMembership(work, directoryGroup, create, ct),
        "workspace" => DirectoryMembership(work, workspaceGroup, create, ct),
        "database" => Database(work, create, ct),
        "training" => moodle.Enrolment(work, create, ct),
        _ => throw new InvalidDataException("The approved task is absent from the provisioner catalogue.")
    };

    public TimeSpan PollInterval => TimeSpan.FromMinutes(1);

    public async ValueTask<bool> IsCompleteAsync(TrainingCheck check, CancellationToken ct) =>
        await moodle.IsComplete(check.Subject, ct);

    public async Task Release(TaskWork work, CancellationToken ct)
    {
        if (work.Task.Kind == "database")
        {
            var target = DatabaseResourceId(work);
            RequireReference(work, target);
            await DeleteKnown("https://management.azure.com" + target + "?api-version=2025-08-01", ArmScope, ct);
        }
        else
        {
            throw new InvalidDataException("Shared access and training records require their own offboarding decision.");
        }
    }

    private async Task<ProviderResult?> GitHubMembership(TaskWork work, bool create, CancellationToken ct)
    {
        var login = Segment(config[$"GitHub:Accounts:{ObjectId(work.Request.Requester)}"], "GitHub:Accounts:<object-id>");
        var path = $"{GitHub}/orgs/{githubOrg}/teams/{githubTeam}/memberships/{login}";
        using var current = await SendGitHub(HttpMethod.Get, path, null, await InstallationToken(ct), ct);
        if (current.StatusCode == HttpStatusCode.NotFound)
        {
            if (!create) return null;
            // Only current organisation members may be assigned here. Onboarding never sends an external invite.
            using var member = await SendGitHub(HttpMethod.Get, $"{GitHub}/orgs/{githubOrg}/memberships/{login}",
                null, await InstallationToken(ct), ct);
            var organisation = await Json(member, ct);
            if (organisation.GetProperty("state").GetString() != "active")
                throw Pending("Waiting for active GitHub organisation membership.");
            using var added = await SendGitHub(HttpMethod.Put, path, new { role = "member" },
                await InstallationToken(ct), ct);
            await ConfirmActive(added, ct);
        }
        else
        {
            await ConfirmActive(current, ct);
        }
        // Team membership can serve other plans. ServiceMind never claims an exclusive right to revoke it.
        return new(work.Task.Operation, $"github:{githubOrg}/{githubTeam}/{login}", Attributable: false, Released: false);
    }

    private static async Task ConfirmActive(HttpResponseMessage response, CancellationToken ct)
    {
        var membership = await Json(response, ct);
        if (membership.GetProperty("state").GetString() != "active")
            throw Pending("Waiting for active GitHub team membership.");
    }

    private async Task<string> InstallationToken(CancellationToken ct)
    {
        if (githubToken is { } cached && cached.ExpiresOn > DateTimeOffset.UtcNow.AddMinutes(2))
            return cached.Token;
        using var key = RSA.Create();
        key.ImportFromPem(await File.ReadAllTextAsync(githubKeyPath, ct));
        var time = DateTimeOffset.UtcNow;
        var header = new JwtHeader(new SigningCredentials(new RsaSecurityKey(key), SecurityAlgorithms.RsaSha256));
        var payload = new JwtPayload
        {
            ["iss"] = appId, ["iat"] = time.AddSeconds(-30).ToUnixTimeSeconds(),
            ["exp"] = time.AddMinutes(5).ToUnixTimeSeconds()
        };
        var jwt = new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(header, payload));
        using var response = await SendGitHub(HttpMethod.Post, $"{GitHub}/app/installations/{installation}/access_tokens",
            new { permissions = new { members = "write" } }, jwt, ct);
        var result = await Json(response, ct);
        var token = result.GetProperty("token").GetString() ?? throw new InvalidDataException("GitHub returned no token.");
        githubToken = new AccessToken(token, result.GetProperty("expires_at").GetDateTimeOffset());
        return token;
    }

    private async Task<ProviderResult?> DirectoryMembership(TaskWork work, string group, bool create, CancellationToken ct)
    {
        var subject = ObjectId(work.Request.Requester);
        if (!await DirectMember(group, subject, ct))
        {
            if (!create) return null;
            using var added = await SendAzure(HttpMethod.Post, $"{Graph}/groups/{group}/members/$ref",
                GraphScope, new Dictionary<string, string> { ["@odata.id"] = $"{Graph}/directoryObjects/{subject}" }, ct);
            if (!added.IsSuccessStatusCode && added.StatusCode != HttpStatusCode.BadRequest)
                added.EnsureSuccessStatusCode();
            if (!await DirectMember(group, subject, ct))
                throw Pending("The configured Entra group's direct membership is awaiting confirmation.");
        }
        // Never remove an independently governed group membership as a consequence of cancelling this plan.
        return new(work.Task.Operation, $"entra:{group}/{subject}", Attributable: false, Released: false);
    }

    private async Task<bool> DirectMember(string group, string account, CancellationToken ct)
    {
        string? page = $"{Graph}/groups/{group}/members?%24select=id&%24top=999";
        while (page is not null)
        {
            var address = new Uri(page);
            if (address.Scheme != "https" || address.Host != "graph.microsoft.com" || !address.IsDefaultPort ||
                address.UserInfo.Length != 0 || address.AbsolutePath != $"/v1.0/groups/{group}/members")
                throw new InvalidDataException("Unexpected Microsoft Graph membership continuation.");
            using var response = await SendAzure(HttpMethod.Get, page, GraphScope, null, ct);
            var items = await Json(response, ct);
            if (items.GetProperty("value").EnumerateArray().Any(item => item.GetProperty("id").GetString() == account))
                return true;
            page = items.TryGetProperty("@odata.nextLink", out var next) ? next.GetString() : null;
        }
        return false;
    }

    private async Task<ProviderResult?> Database(TaskWork work, bool create, CancellationToken ct)
    {
        var resource = DatabaseResourceId(work);
        var path = "https://management.azure.com" + resource + "?api-version=2025-08-01";
        using var current = await SendAzure(HttpMethod.Get, path, ArmScope, null, ct);
        if (current.StatusCode == HttpStatusCode.NotFound)
        {
            if (!create) return null;
            // Resolve the pre-enrolled role before creating a billable resource.
            _ = DatabaseRole(work);
            using var started = await SendAzure(HttpMethod.Put, path, ArmScope,
                new { properties = new { charset = "UTF8", collation = "en_US.utf8" } }, ct);
            started.EnsureSuccessStatusCode();
            if (started.StatusCode is HttpStatusCode.Accepted or HttpStatusCode.Created)
                throw Pending("Azure PostgreSQL database creation is pending.");
        }
        else
        {
            current.EnsureSuccessStatusCode();
        }

        if (work.MayStart)
            await GrantDatabaseAccess(work, ct);
        return new(work.Task.Operation, resource, Attributable: true, Released: false);
    }

    private string DatabaseRole(TaskWork work) => Segment(
        config[$"DatabaseTasks:Roles:{ObjectId(work.Request.Requester)}"], "DatabaseTasks:Roles:<object-id>");

    private async Task GrantDatabaseAccess(TaskWork work, CancellationToken ct)
    {
        var role = DatabaseRole(work);
        var database = DatabaseName(work);
        using var quoting = new NpgsqlCommandBuilder();
        var identifier = quoting.QuoteIdentifier(database);
        var principal = quoting.QuoteIdentifier(role);
        await using (var admin = new NpgsqlConnection(databaseAdmin))
        {
            await admin.OpenAsync(ct);
            await using var transaction = await admin.BeginTransactionAsync(ct);
            await using var command = new NpgsqlCommand(
                $"REVOKE CONNECT ON DATABASE {identifier} FROM PUBLIC; GRANT CONNECT ON DATABASE {identifier} TO {principal}",
                admin, transaction);
            await command.ExecuteNonQueryAsync(ct);
            await transaction.CommitAsync(ct);
        }
        var builder = new NpgsqlConnectionStringBuilder(databaseAdmin) { Database = database };
        await using var target = new NpgsqlConnection(builder.ConnectionString);
        await target.OpenAsync(ct);
        await using var grants = new NpgsqlCommand($"GRANT USAGE, CREATE ON SCHEMA public TO {principal}", target);
        await grants.ExecuteNonQueryAsync(ct);
    }

    private async Task DeleteKnown(string target, string scope, CancellationToken ct)
    {
        using var current = await SendAzure(HttpMethod.Get, target, scope, null, ct);
        if (current.StatusCode == HttpStatusCode.NotFound) return;
        current.EnsureSuccessStatusCode();
        using var released = await SendAzure(HttpMethod.Delete, target, scope, null, ct);
        if (released.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.NoContent) return;
        released.EnsureSuccessStatusCode();
        using var check = await SendAzure(HttpMethod.Get, target, scope, null, ct);
        if (check.StatusCode != HttpStatusCode.NotFound)
            throw Pending("Azure has not confirmed removal of the original resource.");
    }

    private string DatabaseResourceId(TaskWork work) => $"{databaseServer}/databases/{DatabaseName(work)}";
    private static string DatabaseName(TaskWork work) => $"sm_{work.Task.Operation}";

    private static void RequireReference(TaskWork work, string expected)
    {
        if (!work.Task.Attributable || !string.Equals(work.Task.Reference, expected, StringComparison.Ordinal))
            throw new InvalidDataException("The configured provider and recorded release target differ.");
    }

    private async Task<HttpResponseMessage> SendAzure(HttpMethod method, string path, string scope, object? body, CancellationToken ct)
    {
        var token = await azure.GetTokenAsync(new TokenRequestContext([scope]), ct);
        return await Send(method, path, body, token.Token, github: false, ct);
    }

    private Task<HttpResponseMessage> SendGitHub(HttpMethod method, string path, object? body, string token,
        CancellationToken ct) => Send(method, path, body, token, github: true, ct);

    private async Task<HttpResponseMessage> Send(HttpMethod method, string path, object? body, string token,
        bool github, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(method, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (github)
        {
            request.Headers.Accept.ParseAdd("application/vnd.github+json");
            request.Headers.Add("X-GitHub-Api-Version", "2026-03-10");
            request.Headers.UserAgent.ParseAdd("ServiceMind/1.0");
        }
        if (body is not null) request.Content = JsonContent.Create(body);
        return await client.SendAsync(request, ct);
    }

    private static async Task<JsonElement> Json(HttpResponseMessage response, CancellationToken ct)
    {
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken: ct);
    }

    private static HttpRequestException Pending(string reason) =>
        new(reason, null, HttpStatusCode.Accepted);

    private static string ObjectId(string? value) => Guid.TryParse(value, out var parsed)
        ? parsed.ToString() : throw new InvalidOperationException("The target requires a configured Entra object ID.");

    private static string Segment(string? value, string key)
    {
        if (string.IsNullOrWhiteSpace(value) || !Regex.IsMatch(value, @"^[A-Za-z0-9_.-]{1,80}$", RegexOptions.CultureInvariant)
            || value is "." or "..")
            throw new InvalidDataException($"Configure a valid allowlisted provider mapping for {key}.");
        return value;
    }

    public void Dispose()
    {
        client.Dispose();
        moodle.Dispose();
    }
}
