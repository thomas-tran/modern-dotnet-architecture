using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Text.Json;
using Sinew;

namespace ServiceMind.Demo;

[Access(Callers = CallerKinds.User | CallerKinds.Agent)]
public sealed record StreamPlanProgress(string Id) : IStreamQuery<string>;

internal sealed class StreamPlanProgressHandler(PlanViews plans) : IStreamQueryHandler<StreamPlanProgress, string>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async IAsyncEnumerable<string> HandleAsync(StreamPlanProgress query,
        [EnumeratorCancellation] CancellationToken ct)
    {
        var timer = Stopwatch.StartNew();
        string? previous = null;
        while (timer.Elapsed < TimeSpan.FromSeconds(30))
        {
            ct.ThrowIfCancellationRequested();
            // Sinew checks the stream entry. Requests rechecks the caller's access, and an agent's grant, for every snapshot.
            var result = await plans.ReadAsync(query.Id, progressOnly: true, ct);
            if (result.Code != 200) yield break;

            var snapshot = JsonSerializer.Serialize(result.Body, Json);
            if (snapshot != previous)
            {
                previous = snapshot;
                yield return snapshot;
            }
            await Task.Delay(350, ct);
        }
    }
}
