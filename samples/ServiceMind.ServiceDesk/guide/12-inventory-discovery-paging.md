# Enterprise inventory, discovery and paging

This lab exercises ServiceMind's connected configuration graph, signed inventory observations, reviewed reconciliation and durable external paging. Run the React workspace in the local demo profile. The signed integration suite exercises PostgreSQL and a PagerDuty Events API-compatible HTTP fixture.

## 1. Coordinate shared configuration

1. Select **Network Support analyst**. Register a VPN infrastructure item named Shared network gateway.
2. Select **Payroll Support analyst**. Register a Payroll application item named Payroll gateway client.
3. Select **Enterprise inventory manager**. Open **Enterprise inventory**, select the Payroll item, and add the shared VPN item as its dependency. Inspect dependency history. Reversing this edge would create a cycle and is rejected.
4. Select the VPN item. Its downstream impact includes the Payroll application. Switch to Network Support analyst and inspect the same item in Configuration items. Its assessment retains cross-service risk and a count of restricted items. The other service's detailed inventory and edge identities stay within the corresponding permissions.
5. As the enterprise inventory manager, submit a change affecting the shared VPN item. Select **Enterprise inventory reviewer** for independent review. A reviewer with Network Support alone cannot approve the shared impact.

Cross-service relationship changes require an inventory manager assigned to both specialist queues and the current revisions of both endpoints. The tenant graph limits registered items to 500 per service and outgoing relationships to 20 per item. Change and managed remediation assessments use the combined graph when services connect. The graph fingerprint and revision checks invalidate stale approvals. When cross-service links exist, overlapping approved and implementing changes are coordinated conservatively across the connected services.

## 2. Reconcile automated discovery

1. Select **Network inventory manager** and open **Automated discovery**.
2. In the demo collector, enter an external resource ID, observed name, type and proposed criticality. Simulate discovery and open the pending observation.
3. Add an inventory review rationale and accept it. The authoritative record appears in the CMDB with a stable ID.
4. Simulate the same external ID with a changed observed name. Inspect the new observation revision. The approved configuration keeps the previously reviewed values.
5. Update the approved configuration lifecycle in the CMDB before reconciling. A review using its old revision is rejected. Reconcile against the current revision, then inspect the reviewed source snapshot and decision history.

POST /api/discovery/batches accepts a signed workload principal holding ServiceMind.Discovery.Vpn or ServiceMind.Discovery.Payroll. A batch supplies batchId, service, increasing sequence and up to 50 items containing externalId, name, kind and criticality. Canonical external IDs are unique per tenant. Another collector cannot claim an existing source identity. Exact batch replay returns the original receipt. Changed reuse and stale sequences fail. Unchanged observations retain their revision. The pilot bounds the observation inventory at 1,000 per service and new batch acceptance at 120 per service per minute. Reads return at most 100 observations using a keyset cursor.

A review checks both observation and configuration revision. Exact review replay returns the existing configuration without reapplying the update. Missing records from a partial collection do not retire configuration. Reviewers can reject observations. A conflicting type or retired CI requires investigation. The collector inputs describe resources; the application does not dereference supplied resource identifiers.

### Automated Azure collector

The included script lists resources in an explicitly named resource group and submits bounded observations. Schedule it under a dedicated managed identity with Reader on that group and the corresponding ServiceMind discovery application role. Authenticate the CLI on that host.

```powershell
az login --identity
pwsh -File scripts/Invoke-ServiceMindDiscovery.ps1 -Service vpn -Origin 'https://<servicemind-origin>' -SubscriptionId '<subscription-guid>' -ResourceGroup '<dedicated-vpn-inventory-group>' -ApiScope 'api://<servicemind-app-id>/.default'
```

The script projects resource ID, name and type, obtains a workload token without displaying it, and sends batches of 25 observations. A synthetic-file option is restricted to an isolated loopback origin for verifying the executable collector path. [Azure resource listing](https://learn.microsoft.com/cli/azure/resource#az-resource-list) · [Managed identity CLI authentication](https://learn.microsoft.com/cli/azure/authenticate-azure-cli-managed-identity)

## 3. Deliver and acknowledge a critical page

1. Report an organisation-wide VPN issue as Maya. A P1 incident, Network On-call alert and durable trigger event commit together.
2. Select **Network on-call responder**, open **Paging delivery**, and inspect the incident, original paging key and accepted trigger. The demo uses a separate simulated provider ledger.
3. In **On-call inbox**, acknowledge the alert using the authorised responder. A durable acknowledgement event follows the trigger.
4. Hand off the VPN incident as the appropriate analysts, propose recovery, and confirm recovery as Maya. The verified incident enqueues a resolve event. Inspect the three actions against the original paging key.
5. Switch to Payroll on-call and verify that Network On-call delivery history is unavailable.

The production adapter uses PagerDuty's Events v2 HTTPS endpoint with a dedicated routing key for each configured queue. Trigger, acknowledge and resolve use the original correlation key. The payload includes the critical service indication and opaque key. Private incident symptoms and employee details stay in ServiceMind. API acceptance is separate from the responder's acknowledgement. Provider-originated acknowledgements will need identity and webhook qualification before affecting local authority. [PagerDuty Events API contract](https://docs.pagerduty.com/developer/send-alert-event) · [Escalation policies](https://support.pagerduty.com/main/docs/escalation-policies)

Set Paging__Mode=pagerduty and supply separate Paging__RoutingKeys__network-on-call and/or Paging__RoutingKeys__payroll-on-call from scoped secrets. The Azure application template supports optional Key Vault references. Configure the provider's escalation schedule and approved test recipients before enabling actual delivery.

## 4. Inspect failure, load and recovery

```powershell
dotnet build src/ServiceMind.ServiceDesk -c Release
pwsh -File scripts/Test-ServiceMindProduction.ps1 -Binary src/ServiceMind.ServiceDesk/bin/Release/net10.0/ServiceMind.ServiceDesk.exe -VerifyLocalRecovery
```

The signed fixture verifies Events v2 serialization and correlated acceptance over HTTP loopback. It rate limits one trigger and deliberately loses the response to another accepted trigger. A durable attempt and lease commit before network access. Explicit rate-limit rejection permits bounded retries. A lost response or expired dispatch lease retains the original correlation key in an uncertain state and prevents another trigger. Local acknowledgement or verified recovery before the first dispatch suppresses an obsolete trigger. An ambiguous trigger blocks its dependent paging actions while the on-call responder investigates the original provider key.

The suite checks signed collector scopes, source identity, replay, stale review, cross-service approvals and transitive risk. The scalability rehearsal measures a populated graph, discovery batches, concurrent paging execution and permission-scoped read latency. Restore checks reviewed configuration and paging records in a separate PostgreSQL database with external paging disabled.

Before enabling outbound effects on a restored database, reconcile outstanding paging keys and provider operation IDs against the actual provider. Keep live Azure identity, external schedules and deliverability, provider credentials, capacity and managed standby failover in the production qualification gate.

[Verification](../../../docs/servicemind/LOCAL-PRODUCTION-VERIFICATION.md) · [Benchmarks](../benchmarks/pilot-local/README.md) · [Azure pilot](../infra/azure/PILOT.md)
