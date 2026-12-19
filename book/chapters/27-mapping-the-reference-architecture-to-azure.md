# Chapter 27. Mapping the reference architecture to Azure

The local design now names each process, retained record and connection, and its tests name the evidence behind each promise. Sarah asks the team to run the same journey in an Azure sandbox. Alex can replace the RabbitMQ address with another endpoint, but that alone cannot create equivalent subscriptions, permissions or recovery behaviour.

A **cloud mapping** assigns application responsibilities to hosted services and their operating identities. A **managed identity** identifies a workload without embedding a long-lived application secret. A **replica** is a running instance of an application revision. The cloud deployment must preserve Maya’s approved database terms and continue to track the same allocation if a worker restarts or a message is delivered twice.

This chapter chooses the Azure topology. Chapter 28 turns its messaging and identity foundation into source-controlled declarations.

## Preserve responsibility before selecting a product

Start with the local requirement at each boundary.

| Responsibility | Local design | Selected Azure mapping |
| --- | --- | --- |
| HTTP and Requests operations | .NET web host | Azure Container Apps web role |
| Owned relational records | PostgreSQL container | Azure Database for PostgreSQL |
| Discover committed outgoing work | Relay component | Active worker role polling the outbox |
| Directed fulfilment work | RabbitMQ command queue | Service Bus fulfilment queue |
| Independent approval observers | Exchange and separate queues | Service Bus approvals topic and two subscriptions |
| Resource outcomes returning to Requests | Configured outcome route | Service Bus resource-outcomes topic with Requests subscription |
| Provider effects | Controlled simulator | Simulator first, then a separately qualified provider adapter |
| Analysis | Optional local runner | Separately configured inference role or service |

These are teaching choices for one operating model. A team with a different host platform can retain the same contracts and ownership. The design is portable when the responsibilities remain explicit and each adapter is tested under its actual conditions.

Keep the simulator in the cloud exercise. It supplies repeatable lost replies and late success without requiring the first test to create real development resources.

## Map message recipients explicitly

A **Service Bus namespace** groups messaging entities. A queue, as in Chapter 10, distributes work to a logical recipient. A **topic** sends published messages to configured subscriptions, each with its own retained delivery path. Service Bus can also attach a filter that selects which messages enter a subscription. ServiceMind uses none: Sinew 1.0.0 gives each subscription every message of its topic. [Service Bus entities](https://learn.microsoft.com/azure/service-bus-messaging/service-bus-queues-topics-subscriptions)

Use a concrete route table.

| Contract | Entity | Receiving owner |
| --- | --- | --- |
| FulfilRequest, CancelOperation and ReleaseResource | fulfilment queue | Fulfilment |
| RequestApproved | approvals topic, notifications subscription | Notifications |
| RequestApproved | approvals topic, timeline subscription | Timeline |
| ResourceProvisioned and ResourceReleased | resource-outcomes topic, requests subscription | Requests |

The two approval subscriptions are independent. Two replicas of Notifications share notification work. They must not take Timeline's messages or replace its inbox scope.

A queue declaration alone does not determine business order. Repeated delivery and cross-destination ordering still need the application guards from Part III. Service Bus duplicate detection does not replace the consumer's inbox, as the listing below shows. Fulfilment still tracks the original allocation (O7) so it can look up what the provider did if a reply goes missing. Figure 27.1 places these routes in one hosting view.

```mermaid
flowchart TB
    accTitle: Figure 27.1
    accDescr: The web role records changes in PostgreSQL and a relay sends committed work to Service Bus. Fulfilment uses its command queue and the provider. Notifications and Timeline each receive approvals from their own subscription. The outcome topic carries the provider result back to Requests.
    Client[Employee and reviewer] --> Web[Requests web and outcome role]
    Web --> DB[(Owned PostgreSQL records)]
    DB --> Relay[Active outbox relay]
    Relay --> Commands[Service Bus fulfilment queue]
    Relay --> Approvals[Service Bus approvals topic]
    Commands --> F[Fulfilment worker]
    Approvals --> N[Notifications subscription]
    Approvals --> T[Timeline subscription]
    F --> Provider[Provider simulator]
    F --> DB
    Relay --> Outcomes[Resource-outcomes topic]
    Outcomes --> Web
    class Client person
    class DB store
    class Relay,Commands,Approvals,N,T,Outcomes messaging
    class Provider external
```

*Figure 27.1. The relay publishes committed work from its owned outgoing paths. Provider outcomes return through a separate subscription, while observers retain independent work.*

This is a logical hosting view. Several roles may initially share a deployment, but a shared deployment does not combine their table ownership or inbox identities. A process split later needs explicit credentials and connections for each resulting host. The companion's worker is such a shared deployment: one process runs the relay and the Fulfilment, Notifications, Timeline and Requests consumers, each with its own inbox.

## Give every stage a wake-up path

At 09:00 all broker entities are empty. At 09:01 Priya approves a case. The decision and messages commit in PostgreSQL. If the relay has stopped and only broker depth can wake a worker, nothing observes the pending rows.

Watch three signals after that approval. The oldest unsent outbox row gets older, Service Bus still has zero messages, and the consumer has nothing to receive. Adding more consumers leaves the allocation command (M9) waiting in the database until the relay sends it. Keep a relay active, or verify a mechanism that wakes it from pending database work. Once it publishes M9 the queue can wake a consumer. This is why Figure 27.1 shows two wake-up paths: the relay reading PostgreSQL, and the queue waking a consumer.

Container Apps supports declared scaling rules and replica limits. For an always-present role, the configured minimum must retain an active replica. The specific service signal still needs to correspond to that role's actual work. [Container Apps scaling](https://learn.microsoft.com/azure/container-apps/scale-app)

Keep those three signals separate in the test. A zero broker depth may mean no work, an inactive publisher or work already held elsewhere.

Do not use faster scale-out as a remedy for a permanently invalid contract. A rejected payload remains a contract problem regardless of replica count.

### Refuse a mapping that drops a guarantee

Each row of the first table names a responsibility before a product, because a cheaper product can look equivalent until a delivery repeats or the relay stops. The listing writes this chapter's four guarantees as flags. It states which ones each of three responsibilities needs, and checks six proposed mappings against them. A mapping is accepted only when it provides every guarantee its responsibility needs.

The Run step at the end of the chapter says where to save and run the listing.

```csharp
var required = new Dictionary<string, Guarantee>
{
    ["Outbox relay"] = Guarantee.NoticesPendingRows,
    ["Fulfilment inbox"] = Guarantee.DropsRepeatedSend | Guarantee.DropsRedelivery,
    ["Timeline delivery"] = Guarantee.OwnRetainedPath,
};

var cases = new (string Responsibility, string Mapping, Guarantee Provides, string Expected)[]
{
    ("Outbox relay", "worker with one active replica",
        Guarantee.NoticesPendingRows, "accept"),
    ("Outbox relay", "scale to zero on queue depth",
        Guarantee.None, "refuse: NoticesPendingRows"),
    ("Fulfilment inbox", "PostgreSQL inbox per consumer and message",
        Guarantee.DropsRepeatedSend | Guarantee.DropsRedelivery, "accept"),
    ("Fulfilment inbox", "Service Bus duplicate detection",
        Guarantee.DropsRepeatedSend, "refuse: DropsRedelivery"),
    ("Timeline delivery", "own approvals subscription",
        Guarantee.OwnRetainedPath, "accept"),
    ("Timeline delivery", "share the notifications subscription",
        Guarantee.None, "refuse: OwnRetainedPath"),
};

foreach (var (responsibility, mapping, provides, expected) in cases)
{
    var missing = required[responsibility] & ~provides;
    var actual = missing == Guarantee.None ? "accept" : $"refuse: {missing}";
    Console.WriteLine($"{responsibility} -> {mapping}: {actual}");
    if (actual != expected)
        throw new InvalidOperationException($"{responsibility} -> {mapping}");
}

[Flags]
enum Guarantee
{
    None = 0,
    NoticesPendingRows = 1,
    DropsRepeatedSend = 2,
    DropsRedelivery = 4,
    OwnRetainedPath = 8,
}
```

Service Bus duplicate detection is a real broker feature, and it discards a repeated send inside its window. It still cannot stand in for the Fulfilment inbox, because the allocation command, M9, can be delivered again after a lost lock. Scaling the relay to zero on queue depth fails the 09:00 case above, and a shared subscription would let Notifications take Timeline's messages. [Duplicate detection and redelivery](https://learn.microsoft.com/azure/service-bus-messaging/service-bus-message-loss-and-duplicates)

## Separate identity, permission and reachability

Microsoft Entra ID is Azure's identity directory. Its directory tenant ID identifies the organisation's identity boundary. The application's Inventory tenant identifies a ServiceMind data partition. Those identifiers serve different purposes: an authenticated directory identity still needs the explicit application membership mapping developed in Chapter 21.

An identity can be authenticated and still lack permission to receive from a particular subscription. It can have the correct role while name resolution or network rules prevent a connection. **Name resolution** translates a service name into the network address the client contacts.

A **control-plane operation** creates or configures resources. A **data-plane operation** uses them, such as sending a message. A **role assignment** connects an identity, permitted operations and a resource scope.

| Runtime identity | Intended permission | A useful denied operation |
| --- | --- | --- |
| Web/Requests role | Owned database access and outcome receive | Provision a provider resource or publish an arbitrary fulfilment command directly |
| Relay | Claim outgoing rows and send to declared entities | Receive Timeline's messages |
| Fulfilment | Receive commands, write owned jobs and use the scoped simulator | Record Priya's approval |
| Notifications | Receive its approval subscription and write its jobs | Read Timeline's subscription |
| Timeline | Receive its subscription and write its projection | Change Requests' case status |

A shared relay needs the deliberately granted store and send scope for the outgoing paths it serves. More isolated publishers can be introduced when that privilege boundary warrants another deployment. Neither choice should be implicit.

Sinew 1.0.0's Service Bus adapter signs in with Microsoft Entra credentials. Its guide records tests against a fake client and the Service Bus emulator, not a real namespace. A ServiceMind run in a sandbox namespace is therefore the first evidence against the real service. [Sinew 1.0.0 Service Bus guide](https://github.com/thomas-tran/sinew/blob/v1.0.0/docs/guide/transports/azure-service-bus.md)

Database authentication, owned table privileges, migration rights and network access also require configuration. Assigning a managed identity to a container does not establish them automatically.

## Walk one case through the selected mapping

Use a unique environment and run identity for the sandbox so its synthetic O7 cannot be confused with the local observation. The business history remains the same. Figure 27.2 follows one approval through the selected mapping.

```mermaid
sequenceDiagram
    accTitle: Figure 27.2
    accDescr: The web role replies after its PostgreSQL commit. Later the relay sends the original command to Service Bus. Fulfilment commits its inbox and job before completing the delivery. Provider execution still follows that local work.
    participant P as Priya
    participant W as Requests role
    participant D as PostgreSQL
    participant R as Relay role
    participant B as Service Bus
    participant F as Fulfilment role
    P->>W: Approve the current revision
    W->>D: Commit decision and outgoing rows
    W-->>P: Return recorded approval
    R->>D: Claim committed outgoing work
    R->>B: Send original command
    B-->>F: Deliver under receive permission
    F->>F: Commit inbox and original job
    F-->>B: Complete delivery after commit
```

*Figure 27.2. The cloud transport sits after the same local commitment. A completed delivery still precedes the independently reconciled provider outcome.*

This is a design walkthrough. The companion has no Azure host deployment, so follow each step's records and expected outcomes.

1. **Inventory the local acceptance cases.** Preserve revision conflict, producer rollback, duplicate handling and late-result cleanup.
2. **Choose host boundaries.** Record which process runs each role and which identity it uses.
3. **Create messaging entities and scopes.** Establish subscriptions before publishing facts they must receive.
4. **Configure database and network paths.** Test from each actual host, not only from a developer's account.
5. **Start relay and consumers independently.** Verify that each stage can make progress when the preceding one becomes available.
6. **Run the normal case.** Follow one accepted decision through its original operation and provider result.
7. **Remove one permission.** Let Timeline fail while the relay and Notifications continue. Restore only the missing grant and inspect catch-up.
8. **Stop the relay with the broker empty.** Accept another decision and inspect pending publication before restoring the publisher.

Chapter 28 compiles the messaging foundation locally and shows the deployment procedure. Neither static compilation nor an emulator run establishes these cloud outcomes.

## Run, expect, break

**Run.** Save the listing from "Refuse a mapping that drops a guarantee" as `AzureMapping.cs` in an empty folder outside the repository. Run it from that folder with the .NET 10 SDK.

```powershell
dotnet run --file AzureMapping.cs
```

**Expect.** One line per proposed mapping. The three intended mappings print `accept`, and each substitute names the guarantee it lacks.

```text
Outbox relay -> worker with one active replica: accept
Outbox relay -> scale to zero on queue depth: refuse: NoticesPendingRows
Fulfilment inbox -> PostgreSQL inbox per consumer and message: accept
Fulfilment inbox -> Service Bus duplicate detection: refuse: DropsRedelivery
Timeline delivery -> own approvals subscription: accept
Timeline delivery -> share the notifications subscription: refuse: OwnRetainedPath
```

**Break.** Delete `| Guarantee.DropsRedelivery` from the `Fulfilment inbox` entry in `required` and run again. The duplicate-detection line now prints `accept`, and the program stops with `Unhandled exception. System.InvalidOperationException: Fulfilment inbox -> Service Bus duplicate detection`. The refusal came from the written requirement, not from the product, so a team that never writes down the redelivery guarantee will accept the cheaper mapping. Steps 7 and 8 of the walkthrough test the subscription and relay guarantees in a real sandbox. Redelivery after a lost lock needs its own sandbox test: stop Fulfilment after it commits its inbox record for M9 and before it completes the delivery.

The useful cloud result is not simply a green host. It is the same recoverable business journey under different identities, network paths and transport semantics. Chapter 28, *Infrastructure as code and deployment automation*, makes those selected inputs inspectable in source.

[Book contents](../CONTENTS.md) · [Previous chapter](26-testing-the-architecture.md) · [Next chapter](28-infrastructure-as-code-and-deployment-automation.md)
