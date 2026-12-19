using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace ServiceMind.Onboarding.ParityTests;

/// <summary>A reply from the demo host: the status code and, when the body is JSON, the parsed document.</summary>
internal sealed record Reply(int Status, JsonElement? Body)
{
    public JsonElement Json => Body ?? throw new InvalidOperationException($"Status {Status} carried no JSON body.");

    public string? Text(string name) =>
        Body is { ValueKind: JsonValueKind.Object } body && body.TryGetProperty(name, out var value)
            ? value.ValueKind switch
            {
                JsonValueKind.Null => null,
                JsonValueKind.String => value.GetString(),
                _ => value.GetRawText()
            }
            : null;
}

/// <summary>
/// Starts the built onboarding demo host on HTTP loopback with a fresh data directory, in the demo profile, and stops
/// it again. The tests drive it only through HTTP, as the acceptance scripts do.
/// </summary>
internal sealed partial class DemoHost : IAsyncDisposable
{
    private readonly Process process;
    private readonly HttpClient client;

    private DemoHost(Process process, Uri address, string data)
    {
        this.process = process;
        Data = data;
        client = new HttpClient(new HttpClientHandler { UseProxy = false })
        {
            BaseAddress = address,
            Timeout = TimeSpan.FromSeconds(15)
        };
    }

    public string Data { get; }

    public static async Task<DemoHost> StartAsync(CancellationToken ct)
    {
        var root = Metadata("RepositoryRoot");
        var output = Path.Combine(root, "src", "ServiceMind.Demo", "bin", Metadata("Configuration"), "net10.0");
        var assembly = Path.Combine(output, "ServiceMind.Demo.dll");
        if (!File.Exists(assembly)) throw new InvalidOperationException($"Build the demo host first: {assembly}");
        var data = Path.Combine(Path.GetTempPath(), "servicemind-parity", Guid.NewGuid().ToString("N"));

        var info = new ProcessStartInfo(Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") ?? "dotnet")
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
            WorkingDirectory = output
        };
        foreach (var argument in new[]
                 {
                     assembly, "--urls", "http://127.0.0.1:0", "--Demo:Data", data,
                     // The intake analysis must take its rules fallback: no local model runner listens on port 1.
                     "--Demo:OllamaModel", "offline-fixture", "--Demo:OllamaUrl", "http://127.0.0.1:1"
                 })
            info.ArgumentList.Add(argument);

        var process = Process.Start(info) ?? throw new InvalidOperationException("The demo host did not start.");
        var lines = new StringBuilder();
        _ = process.StandardError.ReadToEndAsync(ct);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(30));
        try
        {
            while (await process.StandardOutput.ReadLineAsync(timeout.Token) is { } line)
            {
                lines.AppendLine(line);
                if (Listening().Match(line) is { Success: true } match)
                {
                    // Keep draining the output so the host never blocks on a full pipe.
                    _ = Task.Run(async () =>
                    {
                        while (await process.StandardOutput.ReadLineAsync(CancellationToken.None) is not null) { }
                    }, CancellationToken.None);
                    return new DemoHost(process, new Uri(match.Groups[1].Value), data);
                }
            }
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
        }

        Stop(process);
        throw new InvalidOperationException($"The demo host did not announce a loopback address.\n{lines}");
    }

    public async Task<Reply> SendAsync(string? actor, HttpMethod method, string path, object? body = null,
        string? key = null, CancellationToken ct = default)
    {
        using var request = new HttpRequestMessage(method, path);
        if (actor is not null) request.Headers.Add("X-Demo-Actor", actor);
        if (key is not null) request.Headers.Add("Idempotency-Key", key);
        if (body is not null) request.Content = JsonContent.Create(body);
        using var response = await client.SendAsync(request, ct);
        var text = await response.Content.ReadAsStringAsync(ct);
        JsonElement? json = null;
        if (text.Length > 0 && response.Content.Headers.ContentType?.MediaType is { } media
            && media.Contains("json", StringComparison.Ordinal))
            json = JsonDocument.Parse(text).RootElement.Clone();
        return new Reply((int)response.StatusCode, json);
    }

    /// <summary>Reads the first server-sent event from a progress stream, then closes it.</summary>
    public async Task<(int Status, string? First)> FirstEventAsync(string actor, string path, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.Add("X-Demo-Actor", actor);
        using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
        if (response.StatusCode != HttpStatusCode.OK) return ((int)response.StatusCode, null);
        await using var stream = await response.Content.ReadAsStreamAsync(ct);
        using var reader = new StreamReader(stream);
        while (await reader.ReadLineAsync(ct) is { } line)
            if (line.StartsWith("data: ", StringComparison.Ordinal))
                return (200, line[6..]);
        return (200, null);
    }

    public async ValueTask DisposeAsync()
    {
        client.Dispose();
        Stop(process);
        await Task.Yield();
        try
        {
            if (Directory.Exists(Data)) Directory.Delete(Data, recursive: true);
        }
        catch (IOException)
        {
            // A file handle can outlive the process by a moment on Windows; the directory is in the temp folder.
        }
    }

    private static void Stop(Process process)
    {
        try
        {
            if (!process.HasExited) process.Kill(entireProcessTree: true);
            process.WaitForExit(10_000);
        }
        finally
        {
            process.Dispose();
        }
    }

    internal static string Metadata(string key) =>
        typeof(DemoHost).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().Single(item => item.Key == key).Value!;

    [GeneratedRegex(@"Now listening on:\s+(http://127\.0\.0\.1:\d+)")]
    private static partial Regex Listening();
}
