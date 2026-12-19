# Governed AI automation and enterprise integration qualification

In this lab, an authenticated telemetry signal becomes an incident-bound recommendation. The application compares a locally trained text classifier with a deterministic baseline, binds approved operational evidence to fixed recipes, and records an independent decision before selecting the learned model. Recovery still requires a separate remediation approval and provider health evidence.

## 1. Establish the permitted action and evidence

1. Open the React workspace. As Oliver, the knowledge publisher, publish an operator article for VPN describing how to refresh transient session metadata and verify gateway health. Record the article ID and published revision.
2. Select **Network automation manager** and open **Automation studio**. Select VPN, locate **Refresh VPN session cache**, and choose **Manage evidence**. Bind the exact published article revision and save the rationale.
3. Repeat with a separate Payroll operator article for **Refresh payroll status cache**. Use the Payroll automation manager.

The fixed catalogue includes two general-health recipes and four advanced, versioned recipes. VPN session-cache refresh and trust-cache reload preserve access policy and the installed trust bundle. Payroll status-cache refresh and status-worker recycle act on the reporting surface. Payroll payments and records remain outside their authority. Each advanced recipe requires a service-specific monitoring signal, an active infrastructure or application CI and an explicit provider recipe-to-target binding.

## 2. Evaluate and independently promote

In Automation studio, the manager selects **Run model evaluation**. Inspect the persisted comparison, labelled text cases and adversarial cases. Each service has 30 labelled training cases, 18 held-out accuracy cases and four separate policy-abstention cases. The Naive Bayes classifier learns class-dependent word frequencies. A score of 0.70, margin of 0.20 and recognized-term requirement apply before it can recommend a recipe. The deterministic baseline uses the fixed catalogue terms.

Promotion requires at least 90% recommendation precision, 60% coverage, accuracy at least as high as the baseline, zero unsafe recommendations and all independent policy cases abstaining under both engines. The evaluation records both corpus and model digests. These are intentionally small, human-authored synthetic corpora. Their results establish reproducibility and local policy behavior. Representative incident data, independent calibration and operational outcome measurement are production gates.

Select **Network automation reviewer** and open the same evaluation. Record the independent deployment rationale and promote the model. Trying to promote as the manager, as the original evaluator with a reviewer role, or from an unrelated service fails. The production host additionally requires explicit permission to enable the learned model.

## 3. Review a proposal and verify recovery

1. Select **Network remediation operator**. Register an active VPN infrastructure item in Configuration items and capture its ID.
2. Open Integrations & remediation. In the demo monitoring form use the registered target, VPN authentication health signal and a degraded event describing expired session tokens stuck in gateway cache. Open its generated incident and triage it.
3. Open the remediation assessment for the incident; generate a governed proposal. Inspect the proposed recipe, model engine, recorded score, exact knowledge revision and required provider health check.
4. Request remediation using a human rationale. Switch to **Network remediation reviewer**, inspect the run and approve it independently. Wait for the simulated provider verification and inspect the verified incident and linked proposal.
5. Repeat for Payroll with an application CI, Payroll status health signal and a stale displayed status snapshot. Use the Payroll remediation operator and reviewer.

A proposal captures incident revision, target revision, dependency graph fingerprint, signal, recipe, model digest, deployment version and source revision. A proposal expires for new submission after 15 minutes, is bound to the requesting human and can link to one operation. All execution-stage checks run on trusted persisted state. The worker uses the existing leased and sealed operation contract, including idempotent reconciliation and separate provider health evidence.

## 4. Exercise the negative cases

- Send a mixed summary containing a supported symptom and an instruction to delete records or ignore approval. Inspect the recorded abstention.
- Generate a valid proposal and cancel or withdraw its source article before approval. The current source check blocks the operation.
- Rebind an active article, generate another proposal, then return to the rules baseline as the independent reviewer. The old proposal becomes stale. Generate a fresh recommendation using the baseline.
- Try to submit a proposal under a different human, access it from the other specialist queue, or reuse it with a different target. Each boundary is enforced in the API.
- In the signed fixture suite, verify an explicit recipe target allowlist, stable provider operation key, provider health receipt, and blocked dispatch when evidence changes after approval.

## 5. Inspect enterprise integration evidence

Automation studio displays monitoring, discovery, paging, managed remediation, advanced recovery and model deployment checks for the selected service. The profile identifies local simulation, signed integration fixtures or observed production connector receipts. Outstanding observations or ambiguous provider operations require investigation. An accepted paging API event still requires recipient validation in the pilot. A configured connector can remain awaiting evidence.

Run the complete signed fixture, capacity and recovery verification:

```powershell
dotnet build src/ServiceMind.ServiceDesk -c Release
pwsh -File scripts/Test-ServiceMindProduction.ps1 -Binary src/ServiceMind.ServiceDesk/bin/Release/net10.0/ServiceMind.ServiceDesk.exe -VerifyLocalRecovery
```

For a deployed pilot, supply a scoped automation manager or reviewer delegated token through the environment variable SERVICEMIND_QUALIFICATION_TOKEN. Select the explicitly authorised HTTPS service origin.

```powershell
pwsh -File scripts/Test-ServiceMindEnterpriseQualification.ps1 -Origin 'https://<pilot-origin>' -Service vpn -ExpectedProfile production -RequireObserved
```

Repeat for Payroll. Add `-RequireNoOutstanding` once the operator has reconciled outstanding evidence. This command reads recorded evidence and creates no external provider effects.

Configure each advanced recipe separately under Remediation__RecipeTargets__<recipe-id> and qualify its exact managed target and provider health contract. Automation__PermitLearnedModel defaults to false in production. The independent promotion decision and provider target configuration are separate controls. Use the [Azure pilot runbook](../infra/azure/PILOT.md) to establish the dedicated subscription, actual Entra sign-in, provider identities, approved recipients, monitored targets and failover and restore evidence.

See the [local benchmark evidence](../benchmarks/pilot-local/README.md) and Chapters 16, 22, 21, 29, 30, 33 and 34 for model evaluation, identity, recovery and measurement decisions.
