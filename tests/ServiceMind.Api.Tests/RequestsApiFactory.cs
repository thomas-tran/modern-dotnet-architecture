using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;

namespace ServiceMind.Api.Tests;

/// <summary>
/// Runs the Requests host in memory over a SQLite file in its own temporary folder, which disposal deletes.
/// TestServer leaves <c>Connection.RemoteIpAddress</c> empty and the host refuses every caller that is not
/// loopback, so a test-only startup filter stamps the address the test chooses on each request.
/// </summary>
public sealed class RequestsApiFactory(IPAddress? remoteAddress) : WebApplicationFactory<Program>
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), $"servicemind-api-{Guid.NewGuid():N}");

    public RequestsApiFactory()
        : this(IPAddress.Loopback)
    {
    }

    public string DatabasePath => Path.Combine(folder, "requests.db");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // Program.cs reads both values before it builds the host; host settings reach it as command-line arguments.
        builder.UseSetting("database", DatabasePath);
        builder.UseSetting("urls", "http://127.0.0.1:5081");
        builder.ConfigureTestServices(services =>
            services.AddSingleton<IStartupFilter>(new RemoteAddressFilter(remoteAddress)));
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        // Pooled connections keep the file open on Windows.
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(folder))
            Directory.Delete(folder, recursive: true);
    }

    private sealed class RemoteAddressFilter(IPAddress? address) : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Use((context, call) =>
            {
                context.Connection.RemoteIpAddress = address;
                return call(context);
            });
            next(app);
        };
    }
}
