using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Configuration;

namespace ServiceMind.Fulfilment.Providers;

internal sealed class MoodleConnector : IDisposable
{
    private readonly HttpClient client = new(new SocketsHttpHandler { AllowAutoRedirect = false })
    {
        Timeout = TimeSpan.FromSeconds(12), MaxResponseContentBufferSize = 524288
    };
    private readonly IConfiguration configuration;
    private readonly Uri endpoint;
    private readonly string token;
    private readonly int course;
    private readonly int role;

    internal MoodleConnector(IConfiguration configuration, bool integration = false)
    {
        this.configuration = configuration;
        var url = ProviderConfiguration.Required(configuration["Moodle:BaseUrl"], "Moodle:BaseUrl");
        if (!Uri.TryCreate(url, UriKind.Absolute, out var address)
            || (address.Scheme != "https" && !(integration && address.Scheme == "http" && address.Host == "127.0.0.1"))
            || address.UserInfo.Length != 0 || address.Query.Length != 0 || address.Fragment.Length != 0)
            throw new InvalidOperationException("Configure a Moodle HTTPS site URL or an IPv4 loopback fixture for integration.");
        endpoint = new Uri(address.AbsoluteUri.TrimEnd('/') + "/webservice/rest/server.php");
        token = ProviderConfiguration.Required(configuration["Moodle:Token"], "Moodle:Token");
        course = Positive(configuration["Moodle:CourseId"], "Moodle:CourseId");
        role = Positive(configuration["Moodle:StudentRoleId"], "Moodle:StudentRoleId");
    }

    internal async Task<ProviderResult?> Enrolment(TaskWork work, bool create, CancellationToken ct)
    {
        var user = Account(work.Request.Requester);
        if (!await IsEnrolled(user, ct))
        {
            if (!create) return null;
            await Call("enrol_manual_enrol_users", new Dictionary<string, string>
            {
                ["enrolments[0][roleid]"] = Number(role),
                ["enrolments[0][userid]"] = Number(user),
                ["enrolments[0][courseid]"] = Number(course)
            }, ct);
            if (!await IsEnrolled(user, ct))
                throw new InvalidDataException("The Moodle enrolment has not been confirmed.");
        }
        // Course history may remain relevant after onboarding cancellation.
        return new(work.Task.Operation, $"moodle:course-{course}/user-{user}", Attributable: false, Released: false);
    }

    internal async Task<bool> IsComplete(string account, CancellationToken ct)
    {
        var result = await Call("core_completion_get_course_completion_status", new Dictionary<string, string>
        {
            ["courseid"] = Number(course), ["userid"] = Number(Account(account))
        }, ct);
        return result.GetProperty("completionstatus").GetProperty("completed").ValueKind == JsonValueKind.True;
    }

    private async Task<bool> IsEnrolled(int account, CancellationToken ct)
    {
        var result = await Call("core_enrol_get_users_courses", new Dictionary<string, string>
        {
            ["userid"] = Number(account), ["returnusercount"] = "0"
        }, ct);
        return result.EnumerateArray().Any(item => item.GetProperty("id").GetInt32() == course);
    }

    private async Task<JsonElement> Call(string function, Dictionary<string, string> fields, CancellationToken ct)
    {
        fields["wsfunction"] = function;
        fields["wstoken"] = token;
        fields["moodlewsrestformat"] = "json";
        // Keep the credential in the POST body. Do not emit provider bodies to logs.
        using var content = new FormUrlEncodedContent(fields);
        using var response = await client.PostAsync(endpoint, content, ct);
        response.EnsureSuccessStatusCode();
        var value = await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken: ct);
        if (value.ValueKind == JsonValueKind.Object && value.TryGetProperty("exception", out _))
            throw new InvalidDataException("Moodle did not complete the configured training operation.");
        return value;
    }

    private int Account(string owner)
    {
        if (!Guid.TryParse(owner, out var objectId))
            throw new InvalidDataException("Training requires a verified Entra account.");
        return Positive(configuration[$"Moodle:Accounts:{objectId}"], "Moodle:Accounts:<object-id>");
    }

    private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);
    private static int Positive(string? value, string name) =>
        int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var number) && number > 0
            ? number : throw new InvalidDataException($"Configure a positive Moodle identifier for {name}.");

    public void Dispose() => client.Dispose();
}
