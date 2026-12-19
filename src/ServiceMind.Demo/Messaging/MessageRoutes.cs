using ServiceMind.Fulfilment;
using ServiceMind.Requests;

namespace ServiceMind.Demo;

/// <summary>
/// Who receives each module message, by wire name. The worker subscribes these consumers with Sinew; the demo profile's
/// local relay delivers to the same names. The ledger labels each message with the kind the workspace shows.
/// </summary>
internal static class MessageRoutes
{
    public const string Fulfilment = FulfilmentOptions.ConsumerName;
    public const string Requests = RequestsModule.OutcomesConsumer;
    public const string Timeline = "timeline";
    public const string Notifications = "notifications";

    /// <summary>
    /// The routes the book names: Fulfilment's instructions on the fulfilment queue, approvals for Timeline and
    /// Notifications, and resource outcomes for Requests.
    /// </summary>
    public static IReadOnlyList<string> Recipients(string messageType) => messageType switch
    {
        "requests.fulfil-request" or "requests.cancel-operation" or "requests.release-resource" => [Fulfilment],
        "requests.request-approved" => [Timeline, Notifications],
        "fulfilment.resource-provisioned" or "fulfilment.resource-released" => [Requests],
        _ => []
    };

    /// <summary>The label the ledger shows for a message.</summary>
    public static string Kind(string messageType) => messageType switch
    {
        "requests.request-approved" => "PlanApproved",
        "requests.fulfil-request" => "FulfilRequest",
        "requests.cancel-operation" => "CancelOperation",
        "requests.release-resource" => "ReleaseResource",
        "fulfilment.resource-provisioned" => "ResourceProvisioned",
        "fulfilment.resource-released" => "ResourceReleased",
        _ => messageType
    };
}
