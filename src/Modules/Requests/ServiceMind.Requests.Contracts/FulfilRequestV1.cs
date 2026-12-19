using Sinew;

namespace ServiceMind.Requests.Contracts;

/// <summary>
/// M9: the directed instruction to Fulfilment to perform the allocation the approval owes. Sent to
/// <see cref="RequestsDestinations.Fulfilment"/>. The tenant travels in the envelope.
/// </summary>
/// <param name="RequestId">The case, for example R42.</param>
/// <param name="Revision">The approved review revision.</param>
/// <param name="OperationId">O7: the allocation's own identity. A repeated delivery names the same allocation.</param>
/// <param name="Service">The accepted catalogue item, for example database.dev.</param>
/// <param name="Days">The accepted duration in days.</param>
[Message("requests.fulfil-request", Version = 1)]
public sealed record FulfilRequestV1(string RequestId, int Revision, string OperationId, string Service, int Days);
