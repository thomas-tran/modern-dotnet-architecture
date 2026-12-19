using Sinew;

namespace ServiceMind.Requests.Contracts;

/// <summary>
/// The directed instruction to Fulfilment to release one exact resource that an operation of an approved case created.
/// Requests stages it when a case it cancelled already knows the provider reference, and when it declines an outcome it
/// cannot accept. Sent to <see cref="RequestsDestinations.Fulfilment"/>. Fulfilment matches both the operation and the
/// reference before cleanup, so the instruction can never release another allocation. The tenant travels in the
/// envelope. Like <see cref="FulfilRequestV1"/>, it implements <see cref="IEvent"/> only so a Sinew subscription can
/// deliver it.
/// </summary>
/// <param name="RequestId">The case the operation belongs to, for example R42.</param>
/// <param name="OperationId">The original operation that created the resource, O7.</param>
/// <param name="Reference">The provider reference the operation returned, Ref7.</param>
/// <param name="ReleaseKey">K7: the stable release identity, <see cref="ReleaseKeys.For"/> of the operation.</param>
[Message("requests.release-resource", Version = 1)]
public sealed record ReleaseResourceV1(string RequestId, string OperationId, string Reference, string ReleaseKey) : IEvent;

/// <summary>
/// The release identity both modules derive from an operation. A release Requests asks for and a release Fulfilment
/// starts itself after a late success carry the same key, so a provider sees one release of one resource.
/// </summary>
public static class ReleaseKeys
{
    /// <summary>The release key of <paramref name="operationId"/>: <c>release-</c> followed by the operation.</summary>
    public static string For(string operationId) => $"release-{operationId}";
}
