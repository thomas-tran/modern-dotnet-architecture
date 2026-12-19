using System.Text.Json;
using System.Text.Json.Serialization;

namespace ServiceMind.Requests.Contracts;

/// <summary>The logical transport destinations of the Requests messages.</summary>
public static class RequestsDestinations
{
    /// <summary>
    /// The fulfilment command queue: <see cref="FulfilRequestV1"/>, <see cref="CancelOperationV1"/> and
    /// <see cref="ReleaseResourceV1"/>.
    /// </summary>
    public const string Fulfilment = "fulfilment";

    /// <summary>The approval fan-out: <see cref="RequestApprovedV1"/> for each independent subscriber.</summary>
    public const string Approvals = "approvals";
}

/// <summary>Generated JSON metadata for the version 1 messages, with web (camelCase) names.</summary>
[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(FulfilRequestV1))]
[JsonSerializable(typeof(RequestApprovedV1))]
[JsonSerializable(typeof(CancelOperationV1))]
[JsonSerializable(typeof(ReleaseResourceV1))]
public sealed partial class RequestsContractsJson : JsonSerializerContext;
