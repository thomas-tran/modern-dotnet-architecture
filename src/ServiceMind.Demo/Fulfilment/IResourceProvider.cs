namespace ServiceMind.Demo;

internal sealed record TrainingWork(string Tenant, string Plan, string Owner, int Revision);

internal interface ITrainingCompletionSource
{
    TimeSpan PollInterval { get; }
    Task<bool> IsComplete(TrainingWork work, CancellationToken ct);
}

internal interface IResourceProvider
{
    Task<ProviderResult?> Find(TaskWork work, CancellationToken ct);
    Task<ProviderResult> Apply(TaskWork work, CancellationToken ct);
    Task Release(TaskWork work, CancellationToken ct);
}
