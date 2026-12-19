# Business calendars, monitoring integrations and managed remediation

This companion lab exercises ServiceMind's working-calendar SLA assignment and the execution of an independently approved, bounded provider operation. Run the React workspace using the local demo profile. The synthetic monitoring connector and simulated provider are active in that profile. The signed integration profile exercises the same application storage, Sinew commands and worker contract against PostgreSQL and a separate HTTP provider ledger.

## 1. Publish a working-time SLA

1. Select **Network SLA manager** and open **Business calendars**. Choose Australia/Sydney, Monday to Friday, 09:00 to 17:00. Add 2026-12-25 to the holiday list and publish calendar v1.
2. Preview v1 with an opening timestamp of 2026-12-24 23:00 UTC and a duration of 60 working minutes. The deadline is 2026-12-27 23:00 UTC (Monday 28 December at 10:00 in Sydney). The elapsed interval includes the holiday and weekend.
3. Open **SLA policies**, select priority P2 and choose Calendar v1 as the clock basis. Set response to 60 minutes and resolution to 120 minutes, enter a rationale, and publish.
4. Switch to Maya, report a multiple-user VPN incident, and inspect its assigned policy and clock basis. Select Network SLA manager again, publish a later calendar version with changed hours, and inspect the original incident. Both persisted deadlines remain fixed. A new policy revision must explicitly bind the new calendar before subsequent incidents use it.

The algorithm converts local shift boundaries to UTC and consumes actual elapsed seconds within the shift. It skips holidays and nonworking weekdays. Opening in a nonexistent daylight-saving hour advances to the next valid minute. For a repeated hour, opening uses the earlier occurrence and closing uses the later occurrence. The current calendar supports one shift per working day and explicit dated holidays. Twenty-four-hour service can use elapsed time. Paused clocks, split shifts, recurring holiday rules and cross-calendar assignment are future policy extensions.

## 2. Ingest a monitoring event

1. Select **Network remediation operator**, open **Configuration items**, and register an active VPN infrastructure item with an appropriate criticality. Add a dependent service if you want to inspect the impact traversal.
2. Open **Integrations & remediation**. Select the target, set severity to critical, enter a meaningful synthetic alert description, and click **Simulate monitoring event**.
3. Open the receipt. A critical event creates one P1 incident in Network Support and one on-call alert. Open **Incident queue** and triage the case.
4. Switch to **Network on-call responder**, acknowledge the alert in the on-call inbox, and return to the remediation operator.
5. Refresh the integration assessment. Inspect the ID and revision of both incident and target, dependency impact, risk and the fixed restart recipe.

In production a monitored system obtains an application access token with the service-specific app role. It sends POST /api/integrations/monitoring/events with eventId, service, targetId, severity and summary. The connector identity comes from signed caller context. Its tenant, connector and event identifier form the replay key. The exact replay returns the original incident. Reusing the identifier with a changed payload returns conflict. The incident, activity, alert and SLA assignment commit with the event in one transaction.

## 3. Request and verify execution

1. Enter a remediation rationale and request approval against the assessment. The run stores the exact incident revision, target revision, dependency graph fingerprint, fixed recipe and operation identifier.
2. Select **Network remediation reviewer**. Open the operation, inspect the request and independently approve it. The grant lasts ten minutes and permits one logical operation.
3. The worker claims the run, records its execution intent and checks the provider by tenant and operation. When no receipt exists, it rechecks the grant, current evidence and configured allowlist, then records the attempt before sending the request.
4. The simulated provider saves a separate effect and returns health evidence after a short delay. Refresh or observe the operation detail update. It reaches Completed when the exact approved operation reports success and healthy service. The incident moves to verified and displays the provider reference in its private activity.
5. Repeat for Payroll using **Payroll remediation operator** and **Payroll remediation reviewer**. Their fixed recipe recycles the approved payroll worker. Try to approve with a different specialist queue, submit against an employee-reported incident, or change the target revision before approval. The application rejects these requests.

Employee incidents require requester confirmation. Monitoring incidents require provider verification. A major incident can include either source. Verify monitoring-origin cases through their provider before requesting a requester-guidance workflow for the remaining open employee cases. Analytics include both kinds of verified recovery and preserve observed breaches; the existing predictive model abstains from estimates on the new calendar and monitoring cohorts until comparable training data is qualified.

## 4. Exercise the failure path

```powershell
dotnet build src/ServiceMind.ServiceDesk/ServiceMind.ServiceDesk.csproj
pwsh -File scripts/Test-ServiceMindProduction.ps1 -VerifyLocalRecovery
```

The integration fixture uses dedicated test certificates, a disposable PostgreSQL container, a loopback provider and synthetic data. It commits a provider-side effect and deliberately drops the reply. Two web executors compete for a leased run and reconcile the same operation ID. A provider receipt alone leaves the incident open and permanently closes fresh dispatch. The fixture temporarily hides the recorded receipt to verify that the application retains the original effect and requires status-only reconciliation. Health evidence allows the transaction to record verified recovery exactly once. The script also captures read latency, restarts the database and verifies the operation and its calendar assignment in a logical restore.

| Failure or boundary | Persisted outcome |
| --- | --- |
| Same connector and event identity, same payload | Original incident returned |
| Changed payload, foreign queue or unassigned caller | Conflict or access denied |
| Changed assessment, expired approval or disabled target before first call | Blocked without dispatch |
| Provider accepted effect and connection failed | Uncertain; lookup by the original operation |
| Provider succeeded but health is pending | Verifying; incident stays open |
| Success and exact health evidence with current incident and graph | Completed; incident and audit updated atomically |
| Evidence changes after an attempted operation, or a receipt disappears | Needs attention when evidence cannot safely support completion; retain active target exclusion and reconcile current operation |
| Provider terminal failure | Failed; incident stays open |

The explicit reconciliation action seals dispatch and requests a status-only check against the retained operation. A durable seal also records any accepted provider receipt, even if the receipt subsequently disappears. There are at most three reserved dispatch attempts within the original approval for a missing receipt. A provider must atomically deduplicate PUT by tenant and operation, reject changed parameters, and retain an authoritative health record. Its receipt cannot be substituted for another target. Quarantine unresolved effects for operational investigation. Restored databases must remain disconnected from live remediation until outstanding operation IDs have been reconciled.

## 5. Qualify a production integration

The deployment defaults to a disabled outbound provider. A live adapter must implement the fixed HTTPS origin, authenticated GET and idempotent PUT at /v1/tenants/{tenant}/remediations/{operation}. It must authorize the ServiceMind managed identity and validate the tenant, service, target and recipe against its own inventory. Return the exact operation identity, state (pending, succeeded or failed), healthy flag and bounded reference. Never execute arbitrary commands or addresses from a ticket or model response.

Configure Remediation__BaseUrl, Remediation__Scope, ServiceMind__ManagedIdentityClientId and comma-separated Remediation__AllowedTargets__vpn or Remediation__AllowedTargets__payroll. Use an independently administered provider identity and only permit intended resources. The provided Azure template leaves these settings empty by default. The app must be given live credentials and the provider must be qualified before enabling automatic effects in a real pilot.

See [production design](../../../docs/servicemind/APPLICATION-DESIGN.md), [signed verification](../../../docs/servicemind/LOCAL-PRODUCTION-VERIFICATION.md) and [Azure pilot](../infra/azure/PILOT.md).
