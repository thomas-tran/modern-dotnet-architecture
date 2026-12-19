using System.Text.Json;
using System.Text.Json.Serialization;

namespace ServiceMind.Fulfilment.Contracts;

/// <summary>The logical transport destinations of the Fulfilment messages.</summary>
public static class FulfilmentDestinations
{
    /// <summary>
    /// The resource-outcome channel: <see cref="ResourceProvisionedV1"/> and <see cref="ResourceReleasedV1"/> for the
    /// Requests subscription.
    /// </summary>
    public const string ResourceOutcomes = "resource-outcomes";
}

/// <summary>The confirmed outcomes <see cref="ResourceReleasedV1"/> reports.</summary>
public static class ReleaseOutcomes
{
    /// <summary>The provider confirmed that the exact resource was released.</summary>
    public const string Released = "released";
}

/// <summary>
/// The activities Fulfilment records for a task, in the transaction that records their cause. Other modules and hosts
/// read them through <see cref="IFulfilmentReader.ReadActivityAsync"/>; they are not messages.
/// </summary>
public static class FulfilmentActivities
{
    public const string TaskOutcome = "TaskOutcome";
    public const string ProviderUncertain = "ProviderUncertain";
    public const string ProviderReplyLost = "ProviderReplyLost";
    public const string ResourceReleased = "ResourceReleased";
    public const string DatabaseExpired = "DatabaseExpired";
    public const string NeedsAttention = "NeedsAttention";
}

/// <summary>Generated JSON metadata for the version 1 messages, with web (camelCase) names.</summary>
[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(ResourceProvisionedV1))]
[JsonSerializable(typeof(ResourceReleasedV1))]
public sealed partial class FulfilmentContractsJson : JsonSerializerContext;
