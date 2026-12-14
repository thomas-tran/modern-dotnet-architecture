# Chapter 29. Mapping the reference architecture to Azure

A **cloud mapping** assigns the logical responsibilities of an application to managed infrastructure and runtime hosts. A **managed identity** supplies a workload identity without embedding a long-lived application secret. A **replica** is a running instance of a configured application revision.

Moving ServiceMind to Azure changes deployment, identity, networking and operating conditions. It should preserve the meaning of approval, pending work and provider outcomes. Use the Azure reference layout to map the local responsibilities to managed services, then trace where to verify access and recovery in a deployed environment.

## Name the messaging entities in the cloud view

A **Service Bus namespace** is a boundary for related messaging entities. A **queue** holds deliveries for one logical recipient. A **topic** accepts a published message for distribution to its configured **subscriptions**, each of which retains its own deliveries. A **filter** selects which messages a subscription accepts. Create and test the subscription before publishing a fact it must receive.

For R42, FulfilRequest belongs on the queue consumed by Fulfilment. RequestApproved belongs on an approval topic with separate Notifications and Timeline subscriptions. These are separate delivery paths even when the relay obtains both records from one database commit.

A **deployment revision** in Container Apps is a versioned set of container configuration. Several running **replicas** can execute the same revision. Neither the deployment revision nor a replica identifier becomes the case's review revision or the consumer's logical inbox identity.

## Map responsibilities before products

| Responsibility | Local target | Azure-first candidate |
| --- | --- | --- |
| HTTP and module composition | .NET process | Container Apps web host |
| Durable relational state | PostgreSQL container | Azure Database for PostgreSQL |
| Directed messages | RabbitMQ queue | Service Bus queue |
| Independent approval observers | Fan-out exchange and queues | Service Bus topic and subscriptions |
| Relay and consumers | Hosted components | Active worker host or explicitly scheduled polling |
| Traces and metrics | Local collector/logs | Azure telemetry integration |
| Provider effect | Simulator | Simulator first, then a scoped real adapter |

These are reference choices to qualify, not a universal deployment prescription. A workload with different identity, latency or platform constraints may choose other hosts.

Service Bus queues distribute work to a logical recipient. Topics and subscriptions support independent reactions. The application still needs its inbox and business guards. Native broker duplicate detection has a configured window and cannot replace the intended operation's identity. [Service Bus entities](https://learn.microsoft.com/en-us/azure/service-bus-messaging/service-bus-queues-topics-subscriptions)

## Keep the relay independently runnable

A queue-based scale rule observes messages already in the broker. During a relay outage, pending work may exist only in PostgreSQL while broker depth stays zero. A worker scaled to zero cannot infer that work from the empty queue.

Start the reference deployment with an active relay or a deliberately verified wake-up mechanism that polls the outbox. Consumer scaling and relay wake-up are separate decisions.

```mermaid
flowchart TB
    Client[Employee and reviewer] --> Web[Web host identity]
    Web --> DB[(PostgreSQL decision and outbox)]
    DB -->|Committed outgoing work| Relay[Active relay identity]
    Relay --> Queue[Service Bus queue]
    Relay --> Topic[Approval topic]
    Queue --> Fulfil[Fulfilment worker identity]
    Topic --> Notify[Notifications subscription]
    Topic --> Timeline[Timeline subscription]
    Fulfil --> Provider[Scoped provider adapter]
```

*Figure 29.1. Database polling can progress even when there are no broker messages. Independent subscriptions preserve the local topology's ownership.*

Azure Container Apps offers declarative scaling over several signals. The existence of such a scaler does not establish that one signal observes every stage of this application. Test the chosen rules with the relay stopped and the outbox growing. [Container Apps scaling](https://learn.microsoft.com/en-us/azure/container-apps/scale-app)

## Assign identities by operation

The web host needs its intended database access and authentication integration. It should not automatically receive provider-administration permissions. The relay needs to claim its outgoing rows and send to intended destinations. Consumers need receive access and their own local writes.

The pinned Sinew Service Bus adapter uses Microsoft Entra credentials rather than a connection string. Its upstream guide distinguishes emulator tests from a real namespace. A ServiceMind cloud claim needs its own run against real configured entities. [Pinned transport guide](https://github.com/thomas-tran/sinew/blob/v1.0.0-rc.2/docs/guide/transports/azure-service-bus.md)

Database identity, network access and migration privileges are separate decisions. A managed identity configured on a host does not by itself grant access to every dependency.

## Repeat the original journey in Azure

```mermaid
sequenceDiagram
    participant P as Priya
    participant W as Web host
    participant D as PostgreSQL
    participant R as Relay
    participant B as Service Bus
    P->>W: Approve current revision
    W->>D: Commit decision and outgoing records
    W-->>P: Approval recorded
    R->>D: Poll pending work
    R->>B: Publish to configured destination
    B-->>R: Acceptance under transport contract
    Note over D,B: Consumer commit and provider outcome remain later steps
```

*Figure 29.2. The same local commitment precedes cloud delivery. Acceptance by Service Bus is a transport observation, not a resource allocation result.*

1. **Inventory the tested local behaviour.** Preserve contracts, identity scopes and expected row counts.
2. **Choose the sandbox boundary.** Record subscription, region, resource group and cost assumptions.
3. **Provision and grant narrowly.** Verify the actual permissions of each workload.
4. **Run migrations and start hosts.** Record schema and application revisions.
5. **Approve during transport unavailability.** Confirm a local decision and pending work without another approval.
6. **Pause one subscriber.** Verify other consumers can progress and the paused subscription catches up.
7. **Inspect provider effects.** Keep the simulator initially so intended failures remain controlled.
8. **Remove the environment.** Verify resource and telemetry retention and any remaining charges.

## Preserve contract and transport differences

RabbitMQ and Service Bus differ in delivery locks, settlement, scheduling, ordering and topology management. Map the required semantics deliberately. Per-session ordering needs the appropriate configuration and still does not remove stale external replies.

A migration can expose assumptions that local code hid. If a handler depends on reading another module's tables through a shared connection, a later database or privilege split may fail. If a consumer assumes a failed acknowledgement means no effect committed, redelivery will expose it.

Keep cloud-specific code at adapter and composition boundaries while retaining tests for the actual transport. An interface cannot prove parity between implementations.

## Review the network path for each identity

A role assignment answers whether an identity may perform an operation. Network configuration answers whether the host can reach the service. Both need to be correct, and their failures can look similar from a generic timeout.

Draw the actual path from each host to PostgreSQL, Service Bus and the provider. Record public or private connectivity choices, name resolution and outbound restrictions for the tested sandbox. Avoid copying a development allow-all setting into a production diagram without explanation.

The provider simulator remains valuable in Azure. It lets the cloud exercise reproduce a known late reply and compensation without granting broad real resource-creation access. Qualifying a real provider is a subsequent adapter and operating task.

## Compare cloud observations with local ones

Keep the logical acceptance identities stable while recording the different deployment revision and environment. The local O7 and an Azure test O7 should be distinguishable by environment and run identity so exported results cannot be confused.

An emulator can establish useful API behaviour, but the real namespace introduces identity, network and service configuration that the emulator does not fully represent. Record which environment produced each result. The pinned upstream transport guide is explicit about its tested scope; the book should maintain the same precision.

## Map privileges as carefully as processes

A **control-plane operation** manages a cloud resource, such as creating a messaging entity or changing its permissions. A **data-plane operation** uses the resource, such as sending or receiving a message. A workload can require one without needing the other.

The web host needs its own database access and declared application operations. The relay needs outgoing-message access and send permission to configured destinations. Fulfilment needs receive permission and its operation store. A provider adapter needs only the authority for its intended effect. The deployment identity can have broader provisioning responsibilities under a separate release process.

A **role assignment** connects an identity, a permitted set of operations and a resource scope. Review that scope as part of the architecture. Granting every host a broad role may hide a missing permission during setup while removing the boundary the design intended to demonstrate.

Managed identity addresses how a workload obtains an identity without a long-lived embedded application secret. It does not automatically assign the correct roles or protect a database table. Each target resource still needs its documented authentication and authorisation configuration.

## Distinguish network access from permission

An identity can be permitted while the network path is unavailable. It can also reach a public endpoint while having no right to use it. Diagnose both dimensions.

**DNS** resolves a service name to an address. A **private endpoint** supplies a private network entry point for a supported managed resource. The reference deployment needs a deliberate choice about public or private access, name resolution and which host network reaches each dependency. Those choices depend on the adopter's environment and requirements.

A failed connection should not automatically trigger a wider role assignment. A permission failure should not automatically trigger broader network exposure. Record the actual error class and investigate the corresponding boundary.

## Work the scale-to-zero trap through a timeline

At 09:00 the broker queues are empty and all consumer replicas stop. At 09:01 Priya approves R42. D4, M9 and E9 commit in PostgreSQL. If the relay is stopped and only queue depth can wake the worker, the broker remains empty. No consumer scale event observes the pending database rows.

An active relay or a verified polling wake-up mechanism closes that progress gap. Once M9 reaches Service Bus, a queue signal can help scale the relevant consumer. The two stages observe different retained work.

This is an application-level reasoning exercise built on the platform's configurable scaling mechanisms. It is not a claim that a particular untested scale configuration already meets the reference objective. [Container Apps scaling](https://learn.microsoft.com/en-us/azure/container-apps/scale-app)

## Walk the Azure qualification in stages

1. **Deploy the simulator boundary first.** Keep real provider administration out of the first identity experiment.
2. **Verify workload connections.** Use each host's intended identity and narrow scope.
3. **Run approval with the relay active.** Reconcile decision, delivery and consumer records.
4. **Stop the relay only.** Require pending outbox age to grow without losing the approval.
5. **Restore it.** Require delivery under original identities and one intended allocation.
6. **Remove a consumer grant.** Diagnose and restore that specific permission without broadening unrelated hosts.
7. **Record the environment.** Include application revision, infrastructure revision, identities, topology and the observed outcomes.

The architecture remains the same at the responsibility level. Cloud qualification adds evidence about real identity, networking, managed persistence and transport. Equivalent queue names in a local emulator cannot establish all those properties.

> **Production consideration**
>
> A deployment identity can create messaging entities. Give each runtime identity only the data operations it needs. Verify the relay can send to the approval topic and confirm that the web identity cannot receive or administer those messages. A successful send alone leaves the privilege boundary untested.

## Exercise and worked reasoning

Stop only the relay. Approve a case, then inspect HTTP availability, broker depth and oldest outbox age. The first can remain healthy, the second can be zero and the third can grow. Explain why that is consistent.

Next remove receive permission from a consumer identity. Diagnose the stalled stage without widening every role. Restoring the specific grant and replaying under the same operation identity should resume progress. This exercise ties cloud identity to the same durable obligations the local architecture already names.

[Book contents](../CONTENTS.md) · [Previous chapter](28-building-a-reproducible-local-development-environment.md) · [Next chapter](30-infrastructure-as-code-and-deployment-automation.md)
