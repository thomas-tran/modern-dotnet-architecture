using Microsoft.Extensions.Configuration;
using ServiceMind.Requests.Contracts;

namespace ServiceMind.Fulfilment.Providers;

internal sealed class IntegrationResourceProvider(IConfiguration configuration)
    : IResourceProvider, ITrainingCompletionSource, IDisposable
{
    private readonly MoodleConnector moodle = new(configuration, integration: true);
    private readonly HttpResourceProvider provisioner = new(configuration, integration: true);

    public TimeSpan PollInterval => TimeSpan.FromSeconds(1);

    public Task<ProviderResult?> Find(TaskWork work, CancellationToken ct) => work.Task.Kind == "training"
        ? moodle.Enrolment(work, create: false, ct)
        : provisioner.Find(work, ct);

    public async Task<ProviderResult> Apply(TaskWork work, CancellationToken ct)
    {
        if (work.Task.Kind != "training") return await provisioner.Apply(work, ct);
        return await moodle.Enrolment(work, create: true, ct)
            ?? throw new InvalidDataException("The Moodle enrolment has not been confirmed.");
    }

    public Task Release(TaskWork work, CancellationToken ct) => work.Task.Kind != "training"
        ? provisioner.Release(work, ct)
        : throw new InvalidDataException("Training history is retained after cancellation.");

    public async ValueTask<bool> IsCompleteAsync(TrainingCheck check, CancellationToken ct) =>
        await moodle.IsComplete(check.Subject, ct);

    public void Dispose()
    {
        moodle.Dispose();
        provisioner.Dispose();
    }
}
