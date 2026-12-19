using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Azure.Core;
using Azure.Identity;
using Microsoft.Extensions.Configuration;
using ServiceMind.Fulfilment.Domain;

namespace ServiceMind.Fulfilment.Providers;

internal sealed class HttpResourceProvider : IResourceProvider, IDisposable
{
    private readonly HttpClient client;
    private readonly TokenCredential? credential;
    private readonly string? scope;

    public HttpResourceProvider(IConfiguration configuration, bool integration)
    {
        var url = ProviderConfiguration.Required(configuration["Provisioner:BaseUrl"], "Provisioner:BaseUrl");
        if (!Uri.TryCreate(url, UriKind.Absolute, out var address) ||
            (address.Scheme != "https" && !(integration && address.Scheme == "http" && address.Host == "127.0.0.1")) ||
            address.PathAndQuery != "/" || address.Fragment.Length != 0 || address.UserInfo.Length != 0)
            throw new InvalidOperationException("Configure a provisioner origin with HTTPS in production.");

        client = new HttpClient(new SocketsHttpHandler { AllowAutoRedirect = false })
        {
            BaseAddress = address,
            Timeout = TimeSpan.FromSeconds(15),
            MaxResponseContentBufferSize = 65536
        };
        if (!integration)
        {
            scope = ProviderConfiguration.Required(configuration["Provisioner:Scope"], "Provisioner:Scope");
            if (!scope.EndsWith("/.default", StringComparison.Ordinal))
                throw new InvalidOperationException("Configure the provisioner audience with a /.default scope.");
            var clientId = configuration["ServiceMind:ManagedIdentityClientId"];
            credential = new ManagedIdentityCredential(string.IsNullOrWhiteSpace(clientId)
                ? ManagedIdentityId.SystemAssigned : ManagedIdentityId.FromUserAssignedClientId(clientId));
        }
    }

    public async Task<ProviderResult?> Find(TaskWork work, CancellationToken ct)
    {
        using var response = await Send(HttpMethod.Get, Path(work), null, ct);
        return response.StatusCode == HttpStatusCode.NotFound ? null : await Read(response, work, ct);
    }

    public async Task<ProviderResult> Apply(TaskWork work, CancellationToken ct)
    {
        using var response = await Send(HttpMethod.Put, Path(work), JsonContent.Create(new
        {
            operation = work.Task.Operation, tenant = work.Request.Tenant, plan = work.Request.Id,
            subject = work.Request.Requester, task = work.Task.Kind,
            durationDays = work.Task.Kind == "database" ? (int?)work.Request.Days : null
        }), ct);
        var result = await Read(response, work, ct);
        if (result.Released) throw new InvalidDataException("The provisioner returned a released result during allocation.");
        return result;
    }

    public async Task Release(TaskWork work, CancellationToken ct)
    {
        var key = TaskRules.ReleaseKey(work.Task.Operation);
        using var response = await Send(HttpMethod.Put, Path(work, $"releases/{key}"), JsonContent.Create(new
        {
            operation = work.Task.Operation, reference = work.Task.Reference, releaseKey = key
        }), ct);
        var result = await Read(response, work, ct);
        if (!result.Released || result.Reference != work.Task.Reference || !result.Attributable)
            throw new InvalidDataException("The provisioner has not confirmed release of the recorded resource.");
    }

    private static string Path(TaskWork work, string? action = null)
    {
        var tenant = Uri.EscapeDataString(work.Request.Tenant);
        var resource = $"v1/tenants/{tenant}/operations/{work.Task.Operation}";
        return action is null ? resource : $"{resource}/{action}";
    }

    private async Task<HttpResponseMessage> Send(HttpMethod method, string path, HttpContent? body, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(method, path) { Content = body };
        if (credential is not null)
        {
            var access = await credential.GetTokenAsync(new TokenRequestContext([scope!]), ct);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", access.Token);
        }
        return await client.SendAsync(request, ct);
    }

    private static async Task<ProviderResult> Read(HttpResponseMessage response, TaskWork work, CancellationToken ct)
    {
        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<ProviderResult>(cancellationToken: ct);
        if (result is null || result.Operation != work.Task.Operation ||
            string.IsNullOrWhiteSpace(result.Reference) || result.Reference.Length > 512)
            throw new InvalidDataException("The provisioner result does not identify the original operation and resource.");
        return result;
    }

    public void Dispose() => client.Dispose();
}
