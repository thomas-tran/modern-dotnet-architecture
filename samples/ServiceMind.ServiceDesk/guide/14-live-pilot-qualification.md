# Live enterprise pilot qualification

ServiceMind records qualification evidence against the deployed application identity and immutable image digest. Each observation receives an independent review. The workspace exposes eleven required release gates covering Azure deployment, Entra sign-in, authorization, VPN and Payroll paging, VPN and Payroll remediation, scalability, application recovery, PostgreSQL failover and point-in-time restore.

## Establish the dedicated Azure context

Use the [Azure pilot runbook](../infra/azure/PILOT.md) to provision the dedicated resource group in the intended trial or authorized pilot subscription. Confirm actual subscription and tenant identifiers after interactive sign-in. Check costs and regional availability before enabling the HA database or provisioning a recovery server. The Azure preflight accepts the explicitly identified Azure context and reads configuration and anonymous application endpoints.

```powershell
pwsh -File scripts/Test-ServiceMindAzurePilot.ps1 -SubscriptionId '<subscription-guid>' -TenantId '<tenant-guid>' -ResourceGroup '<pilot-group>' -PreflightOnly -EvidencePath artifacts/pilot-context.json
```

After the pilot is deployed, supply the exact Container App and PostgreSQL server names and omit `-PreflightOnly`. The report checks immutable deployment identity, HTTPS ingress, database readiness, private networking, backup retention, configured standby, zonal environment, separate managed identities and Key Vault references, required Entra assignment, exact callback and PKCE challenge. Review the actual Azure role assignments and database privileges alongside these configuration observations.

In the 18 December 2026 local rehearsal, the cached Free Trial tenant returned Azure identity error AADSTS90002. The preflight consequently recorded blocked authenticated-context access and no pilot origin. Actual provisioning and the following live tests require an active dedicated subscription and authorized credentials.

## Qualify browser access and isolation

Assign distinct test users the specialist queues and roles from the application registration. Open the approved HTTPS pilot with the interactive qualification runner. The user completes Microsoft authentication in the opened browser.

```powershell
$env:SERVICEMIND_CHROME='C:/Program Files/Google/Chrome/Application/chrome.exe'
node frontend/qualify-pilot-browser.mjs 'https://<pilot-origin>' network artifacts/entra-network.json
```

Repeat using a Payroll test user and an enterprise user with both specialist queues, selecting payroll or enterprise respectively. The runner verifies signed session roles, accessible and denied service catalogues, anonymous API denial, missing anti-forgery rejection, secure session-cookie settings and local sign-out. Use a separate unassigned test identity to verify assignment enforcement and retain the denial evidence. Exercise workload identities, wrong tenant, wrong queue and independent approval, and record the outcome in the authorization gate.

## Qualify the intended provider effects

Create approved synthetic critical incidents in VPN and Payroll using the intended PagerDuty test services and assigned responders. Acknowledge them locally and verify recovery. Inspect the exact trigger, acknowledge and resolve records. Record the intended recipient's actual notification and acknowledge/resolve timeline. A separate read-only PagerDuty API credential can correlate the provider alert with the original opaque ServiceMind paging key.

```powershell
pwsh -File scripts/Test-ServiceMindLiveProvider.ps1 -Origin 'https://<pilot-origin>' -Mode paging -Service vpn -ServiceMindRecordId '<incident-id>' -PagerDutyIncidentId '<provider-incident-id>' -PagerDutyAlertId '<provider-alert-id>' -PagerDutyServiceId '<test-service-id>' -EvidencePath artifacts/pagerduty-vpn.json
```

Provide the delegated qualification token through SERVICEMIND_QUALIFICATION_TOKEN, the scoped on-call token through SERVICEMIND_PAGING_TOKEN and the dedicated read-only PagerDuty token through SERVICEMIND_PAGERDUTY_READ_TOKEN. The script issues GET requests, checks the production evidence profile, the accepted local lifecycle, exact PagerDuty alert key, intended service and resolved status. Acknowledge the approved recipient's observed delivery independently before reviewing the gate. [PagerDuty alert retrieval](https://docs.pagerduty.com/developer/api/reference/rest/incidents/get-incident-alert) · [API key access](https://docs.pagerduty.com/account-admin/api-access-keys)

For remediation, exercise an explicitly allowlisted disposable target for each service with signed monitoring telemetry. The operator requests the bounded recipe and an independent reviewer approves it. Verify the real managed target and examine the provider's operation audit, identity, exact action count and independent health evidence.

```powershell
pwsh -File scripts/Test-ServiceMindLiveProvider.ps1 -Origin 'https://<pilot-origin>' -Mode remediation -Service vpn -ServiceMindRecordId '<run-id>' -RemediationOrigin 'https://<qualified-provider>' -TenantId '<tenant-guid>' -ExpectedTargetId '<disposable-ci-id>' -ExpectedRecipe 'refresh-vpn-session-cache-v1' -EvidencePath artifacts/remediation-vpn.json
```

Supply SERVICEMIND_REMEDIATION_TOKEN and SERVICEMIND_PROVIDER_READ_TOKEN through the secure test environment as well as the qualification token. This read-only check correlates completed remediation, separate reviewer, sealed dispatch, verified incident and the exact external provider operation and health receipt. Repeat in Payroll. The provider audit and managed effect are reviewed alongside the returned evidence.

## Measure live load and recovery

Record the dataset, exact workload schedule, application revision, replica counts, resource usage, failures and latency. Use `scripts/measure-pilot.mjs` under the appropriate delegated test identity for desk, analytics, integrations, inventory, automation and pilot-qualification workloads. Select the agreed rate and duration within the pilot capacity and provider limits.

For application recovery and the database standby exercise, first create and verify a synthetic marker in the intended specialist queue. Run the recovery probe, then execute the authorized fault exercise in the dedicated pilot. Repeat for the managed database scenario only when HA is configured.

```powershell
pwsh -File scripts/Measure-ServiceMindPilotRecovery.ps1 -Origin 'https://<pilot-origin>' -MarkerIncidentId '<verified-marker-id>' -Scenario application-replica -Seconds 120 -EvidencePath artifacts/replica-recovery.json
```

The probe records readiness and signed marker reads under load. Match its interval to the actual Azure operation. Record outages, latency, recovered access and stable results. [Container Apps revision recovery](https://learn.microsoft.com/azure/container-apps/revisions-manage) · [PostgreSQL high availability](https://learn.microsoft.com/azure/postgresql/high-availability/concepts-high-availability)

For point-in-time restore, record two synthetic incident markers on either side of the requested recovery point. Use an isolated restored server and verification-only deployment with outbound paging and remediation disabled. With the same assigned human test identity, verify that the earlier marker is present and the later marker is absent. Verify the retained approvals, permissions and known operation identities.

```powershell
pwsh -File scripts/Test-ServiceMindPilotRestore.ps1 -SourceOrigin 'https://<pilot-origin>' -RestoreOrigin 'https://<verification-origin>' -BeforeMarkerId '<before-id>' -AfterMarkerId '<after-id>' -RestorePoint '<utc-restore-point>' -EvidencePath artifacts/pitr.json
```

Record actual Azure operation times and restored data boundaries to measure RPO and RTO. The verification command checks marker scope and disabled connector configuration. [PostgreSQL backup and restore](https://learn.microsoft.com/azure/postgresql/flexible-server/concepts-backup-restore)

## Record and independently review

1. Sign in as an enterprise automation manager assigned to both specialist queues. In **Pilot qualification**, inspect the deployment and image digest.
2. Calculate the SHA-256 of the original sanitized evidence file. Submit its opaque reference, actual observation time, bounded summary and outcome (passed, failed or blocked) for the corresponding gate.
3. As a separate enterprise automation reviewer, inspect the original evidence, verify the hash and record the independent decision. Accepting a blocked or failed result preserves that state.
4. Submit newer evidence when the gate is retested. Inspect version history and pending review. A different image digest or deployment has its own record scope.

In the local companion choose the Enterprise automation manager and reviewer demo accounts. Local evaluation displays rehearsal provenance. The signed fixture records and restores the same governance structure for inspection.

The local tests and preflight blocker are documented in the [verification record](../../../docs/servicemind/LOCAL-PRODUCTION-VERIFICATION.md). Production release remains contingent on actual pilot evidence and independent review.
