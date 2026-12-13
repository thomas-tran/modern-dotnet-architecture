# Chapter 29. Mapping the reference architecture to Azure

**Manuscript draft · Proposed design and exercise**

An afternoon of analysing onboarding tickets competes with traffic from managers opening their review queues. In the local lab one host is convenient. On Azure, the team wants to control worker concurrency and privileges without scaling every HTTP instance at the same rate.

## The design

Keep the business modules and their data ownership across both layouts. The web host accepts requests and records durable decisions. A relay observes PostgreSQL pending work and publishes to the broker. A worker claims broker deliveries and performs the next task. The relay and consumers can share a deployment initially if that satisfies isolation and scaling needs.

The relay needs an independent wake-up path. A broker trigger cannot wake a relay for a record that has not yet reached the broker. Keep an active relay at first or prove that another polling mechanism meets the recovery objective. Map local RabbitMQ destinations to Azure Service Bus queues or topics with explicit recipients and subscriptions.

## Follow the request

```mermaid
sequenceDiagram
    participant A as Employee
    participant B as Web host
    participant C as PostgreSQL
    participant D as Relay host
    participant E as Service Bus
    participant F as Worker host
    A->>B: Submit or review request
    B->>C: Commit decision and outbox
    B-->>A: Pending status
    D->>C: Poll pending rows
    D->>E: Send command or publish fact
    E->>F: Deliver to named consumer
    F->>C: Persist scoped inbox and result
```

*Figure 29.1. The relay observes the database directly. The worker observes only broker deliveries after publication.*

## Walk through the steps

1. **Measure the pressure.** Compare HTTP response times and oldest worker job during an analysis spike. Identify the workload or privilege the split needs to isolate.

2. **Move the hosted components.** Use the same feature project and registration where possible. Change composition, database topology and transport configuration at each host.

3. **Map identities.** Give consumer and relay the roles needed for their specific paths. The browser-facing host should not have provider administration rights.

4. **Choose broker topology.** Use a queue for one logical command recipient and separate subscriptions for independent event consumers. Compare retry, ordering, expiry and lock behaviour with RabbitMQ.

5. **Plan worker readiness.** Keep the outbox poller active or verify a deliberate wake-up trigger. Expose backlog and last successful broker send separately from API readiness.

### Three different signals during a relay outage

| Observation | Example after the relay stops | Interpretation |
| --- | --- | --- |
| HTTP status | Approval succeeds | The local write is available |
| Broker queue depth | Zero | Pending messages may still be outside the broker |
| Oldest pending outbox age | Growing | The relay has not caught up |

These values can all be true simultaneously. A scaling strategy based solely on broker depth will leave the relay stopped in that case. A readiness endpoint that treats every relay delay as an HTTP outage can hide the useful ability to accept work. Document which threshold changes each component's health status.

## Exercise and expected evidence

Stop the relay while leaving the worker listening. Approve a request. The queue depth may remain zero while the outbox grows. Restart the relay and follow the row through both stages. This exercise explains why queue depth alone cannot drive relay scaling.

## Trade-offs and limits

A split increases operating overhead. Start with a shared worker deployment unless a distinct identity, runtime or load profile justifies extracting part of it. The Azure exercise needs real sandbox evidence before claiming equivalent broker behaviour.

## Carry the decision forward

Chapter 30 creates a repeatable environment for this topology and limits which component can act on each resource.

[Book contents](../CONTENTS.md) · [Previous · 28. Building a reproducible local development environment](../CONTENTS.md) · [Next · 30. Infrastructure as code and deployment automation](30-infrastructure-as-code-and-deployment-automation.md)
