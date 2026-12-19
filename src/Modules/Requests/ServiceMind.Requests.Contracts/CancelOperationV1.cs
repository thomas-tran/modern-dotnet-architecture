using Sinew;

namespace ServiceMind.Requests.Contracts;

/// <summary>
/// The directed instruction to Fulfilment to stop the allocation an approved case owed. Sent to
/// <see cref="RequestsDestinations.Fulfilment"/>. Fulfilment records it even if M9 arrives later.
/// Like <see cref="FulfilRequestV1"/>, it implements <see cref="IEvent"/> only so a Sinew subscription can deliver it.
/// </summary>
/// <param name="RequestId">The cancelled case.</param>
/// <param name="Revision">The revision that was approved.</param>
/// <param name="OperationId">The original allocation, O7.</param>
/// <param name="CancelledAt">When the cancellation committed, in UTC.</param>
[Message("requests.cancel-operation", Version = 1)]
public sealed record CancelOperationV1(string RequestId, int Revision, string OperationId, DateTimeOffset CancelledAt) : IEvent;
