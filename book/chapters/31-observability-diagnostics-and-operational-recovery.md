# Chapter 31. Observability, diagnostics and operational recovery

**Manuscript draft · Proposed design and exercise**

An employee reports that R42 has been “waiting for fulfilment” for an hour. The web API is healthy, and retrying the page yields the same status. Support needs to tell whether the relay is stuck, delivery was rejected or the provider is uncertain.

## The design

Use business IDs to correlate a request, revision and operation across several traces. Keep message IDs for delivery troubleshooting. A single HTTP trace can finish long before the provider acts. Linking asynchronous activity is more useful than forcing every retry into one artificially long request.

Observe oldest pending outbox age, last successful send, queue backlog, worker retries, delayed jobs and quarantine. A transport dead-letter queue and an application quarantine may represent different reasons and different recovery tools. Review which one holds the original record and how replay restores the intended processing context.

## Follow the request

```mermaid
sequenceDiagram
    participant A as Operator
    participant B as Request history
    participant C as Relay and broker telemetry
    participant D as Consumer operations
    participant E as Provider
    A->>B: Look up request R42 and operation O7
    B-->>A: Approved and pending
    A->>C: Find message M9 and delivery status
    C-->>A: Sent and delivery rejected
    A->>D: Inspect quarantine reason
    A->>E: Reconcile O7 before replay
    A->>D: Replay after resolving cause
    D-->>B: Record recovered outcome
```

*Figure 31.1. The operator starts with the request's pending obligation and follows it to the failed boundary before reissuing work.*

## Walk through the steps

1. **Start with the case.** Read the last business transition, request revision and intended operation. Capture IDs and timestamps without copying private ticket text.

2. **Follow the next obligation.** Locate the outbox record. If it is pending, inspect relay health, lease and publication failures. If sent, follow the delivery record.

3. **Identify the failure class.** Distinguish transient outages from invalid contracts and permission problems. Bound retries. Preserve quarantined evidence and show the blocking reason.

4. **Reconcile first.** For uncertain external effects, check by operation ID. Confirm the request remains active. Replay a known safe command for the original operation under operator authorisation.

5. **Confirm recovery.** Verify that the provider outcome and user-visible state match. Check the backlog has drained, capture time to recover and update the runbook.

### Work through one trace by hand

At 09:12 R42 is approved and M9 is pending. At 09:13 the relay records M9 as sent. The consumer receives it and classifies the delivery as invalid. The provider has no record of O7. These observations point away from the web path. First establish why the contract failed. Restore a compatible handler or route the case to review, then replay only when the intended scope and operation are still valid. A working trace shows the rejected attempt, the operator action and the eventual provider outcome as distinct events.

## Exercise and expected evidence

In the Azure sandbox, revoke a worker permission after delivery or inject a malformed message. Diagnose the cause using only the intended telemetry. Restore permissions or repair the contract, run controlled replay and count external effects. Show how the user sees the recovered result.

## Trade-offs and limits

Retries can amplify an outage. An operator replay should have an auditable decision and appropriately scoped access. Quarantine tooling needs context such as stable IDs and failure reasons, but default logs and traces should exclude ticket contents, credentials and confidential model prompts.

## Carry the decision forward

Chapter 32 uses these observations to organise service objectives, cost and ownership decisions.

[Book contents](../CONTENTS.md) · [Previous · 30. Infrastructure as code and deployment automation](30-infrastructure-as-code-and-deployment-automation.md) · [Next · 32. Reliability, security and production readiness](32-reliability-security-and-production-readiness.md)
