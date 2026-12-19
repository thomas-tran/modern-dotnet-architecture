namespace ServiceMind.Requests.Contracts;

/// <summary>A staff case whose course completion the training poller checks.</summary>
/// <param name="Tenant">The tenant of the case.</param>
/// <param name="RequestId">The case, for example R42.</param>
/// <param name="Subject">The requester whose completion is checked.</param>
/// <param name="Revision">The revision the completion will be recorded against.</param>
public sealed record TrainingCheck(string Tenant, string RequestId, string Subject, int Revision);

/// <summary>
/// A learning system that reports course completion. Requests polls it from the worker, which holds the learning
/// system's credentials; the connector that implements it may live in another module, so the port is a contract.
/// </summary>
public interface ITrainingCompletionSource
{
    /// <summary>How long the poller waits between rounds.</summary>
    TimeSpan PollInterval { get; }

    /// <summary>Whether <paramref name="check"/>'s subject has completed the course.</summary>
    ValueTask<bool> IsCompleteAsync(TrainingCheck check, CancellationToken ct);
}
