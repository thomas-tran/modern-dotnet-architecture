using Sinew;

namespace ServiceMind.Fulfilment.Contracts;

/// <summary>
/// The fact that a provider confirmed a resource for one task operation of an approved case, Ref7 for O7. Fulfilment
/// stages it in the transaction that records the provider result, including a success that arrives after cancellation.
/// Published to <see cref="FulfilmentDestinations.ResourceOutcomes"/> for the Requests subscription, which decides
/// whether to accept readiness or to ask for the exact resource to be released. It is evidence of an external result,
/// not a command to make the case ready. The tenant travels in the envelope.
/// </summary>
/// <param name="RequestId">The case, for example R42.</param>
/// <param name="Revision">The approved revision the operation was started for.</param>
/// <param name="OperationId">The task's own operation identity, the one the provider saw.</param>
/// <param name="Task">The task kind, one of the onboarding catalogue's required tasks.</param>
/// <param name="Reference">The provider's reference for the resource, Ref7.</param>
/// <param name="Attributable">
/// Whether this operation created the resource, so releasing it is owed. Shared or pre-existing access is not.
/// </param>
[Message("fulfilment.resource-provisioned", Version = 1)]
public sealed record ResourceProvisionedV1(
    string RequestId,
    int Revision,
    string OperationId,
    string Task,
    string Reference,
    bool Attributable) : IIntegrationEvent;
