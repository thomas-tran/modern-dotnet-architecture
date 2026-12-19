using Sinew;

namespace ServiceMind.Fulfilment.Contracts;

/// <summary>
/// The fact that a provider confirmed the release of the resource an operation created, under its release key.
/// Fulfilment stages it in the transaction that records the confirmation, whether Requests asked for the release, a
/// cancellation found a late success or a temporary database expired. Published to
/// <see cref="FulfilmentDestinations.ResourceOutcomes"/> for audit and operator visibility in Requests. The tenant
/// travels in the envelope.
/// </summary>
/// <param name="RequestId">The case, for example R42.</param>
/// <param name="OperationId">The original operation that created the resource, O7.</param>
/// <param name="ReleaseKey">K7: the release identity the provider saw.</param>
/// <param name="Outcome">The confirmed outcome, one of <see cref="ReleaseOutcomes"/>.</param>
[Message("fulfilment.resource-released", Version = 1)]
public sealed record ResourceReleasedV1(string RequestId, string OperationId, string ReleaseKey, string Outcome)
    : IIntegrationEvent;
