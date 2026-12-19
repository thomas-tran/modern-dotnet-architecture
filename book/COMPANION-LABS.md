# Companion labs and pilot evidence

The service desk sample in `samples/ServiceMind.ServiceDesk` grows ServiceMind beyond Maya's onboarding request into IT service management. It is a separate solution with its own build and checks, described in its [README](../samples/ServiceMind.ServiceDesk/README.md). It covers incidents, knowledge, change, major incidents, analytics, integrations, paging and governed automation. Each note below applies the ideas of one chapter to those workflows. Read a chapter first, then use its note and lab to see the same reasoning in a different setting. The notes describe local runs with synthetic data and signed test identities unless they say otherwise. Cloud and live-provider qualification are outside this edition; each note links its recorded local evidence.

## Chapter 10. Commands, queries, events and their contracts

A monitoring event uses a different identity from a human incident report. The signed workload token supplies the tenant and connector. The event identifier deduplicates deliveries within that connector, and changed payload reuse fails. A transaction commits the event, incident, SLA assignment and critical alert. The [monitoring integration lab](../samples/ServiceMind.ServiceDesk/guide/11-business-calendar-integrations-remediation.md) lets the reader inspect the resulting incident and receipt.

Discovery is an observation contract from a named workload identity. ServiceMind deduplicates exact batches and rejects changed payload reuse or stale source sequences. A review connects an observation revision to a configuration revision before authoritative records change. Paging events carry a stable incident correlation key and action. The PagerDuty adapter transmits minimal operational identity and severity. The [inventory and paging lab](../samples/ServiceMind.ServiceDesk/guide/12-inventory-discovery-paging.md) exercises both contracts.

## Chapter 13. Idempotency, inboxes and duplicate delivery

The discovery inbox retains an accepted receipt using its connector, service and batch identifier. Monotonic source sequences prevent delayed batches from replacing current inventory observations. Exact review replay returns the existing decision outcome. PagerDuty correlation has a distinct lifetime. A trigger can create an incident after the previous alert has resolved, so ServiceMind retries explicit rate-limit rejection and retains ambiguous dispatches for operator investigation. The [inventory and paging lab](../samples/ServiceMind.ServiceDesk/guide/12-inventory-discovery-paging.md) shows the discovery inbox and the paging retries.

## Chapter 15. Sagas, compensation and long-running processes

### Follow a second long-running workflow

The [major incident and recovery lab](../samples/ServiceMind.ServiceDesk/guide/09-major-incident-recovery.md) illustrates a process whose effects belong to one database. A commander links a P1 VPN incident and a related report. An independent reviewer approves the saved target revisions and the exact requester-facing guidance. A background executor commits the incident updates, workflow state and activity together. After restart another executor may observe the run in confirmation state and continue waiting. Both requesters must separately verify recovery before the process records completion. The transaction protects the local effects, and the saved process state accounts for the human wait.

Try changing the linked incident's queue after approval while execution is paused. On restart the workflow blocks before writing any requester guidance. This illustrates why a retained instruction needs its accepted scope and the state assumptions that are rechecked at execution.

Managed remediation extends the recovery pattern to a provider call that can change infrastructure. The worker persists the operation ID and exact human-approved terms before any dispatch. It queries the provider by that identity after a lost response. A receipt establishes the provider's accepted effect and permanently closes dispatch. The worker may still query the original operation, even after the receipt goes missing. Healthy service evidence establishes whether the monitoring incident can be verified. The worker rechecks the incident and configuration evidence when recording completion. An unresolved operation retains its exclusion on the target, even when the approval expires. Exercise the provider response loss in the [calendar and remediation lab](../samples/ServiceMind.ServiceDesk/guide/11-business-calendar-integrations-remediation.md).

## Chapter 16. Where artificial intelligence belongs in an application

### Predict recovery from observed outcomes

The [analytics and SLA companion lab](../samples/ServiceMind.ServiceDesk/guide/10-analytics-sla.md) introduces another task. A service manager wants to know which active incidents are at risk of missing their original resolution target. The application estimates recovery survival from comparable historical cases. It uses requester confirmations as events and unresolved cases as right-censored observations. For an open case, the conditional estimate depends on its elapsed age and captured target. A minimum evidence rule determines when the assistant abstains.

The implementation holds out matured deadlines after a fixed training cutoff. It computes the Brier score from predicted breach probabilities and subsequent observed outcomes. The controlled synthetic PostgreSQL exercise evaluated 601 cases and produced a Brier score of 0.0002 on deliberately separable service patterns. Evaluate calibration and useful intervention outcomes on representative pilot data before using the estimate operationally. The model has no capability to alter an SLA or approve an incident action.

### A locally trained recipe classifier

ServiceMind’s Automation module trains a small multinomial Naive Bayes classifier from a labelled corpus and compares it with fixed recipe rules. Separate held-out examples and adversarial policy cases measure recommendation precision, accuracy, coverage and abstention. A normalised model score ranks the supported recipe classes. The independent policy gate, the current incident and CI state and the explicit provider target allowlist determine whether a recommendation can become an action. The synthetic corpus establishes a reproducible exercise. Representative incident calibration and production outcome evidence are separate release gates.

[Governed automation companion lab](../samples/ServiceMind.ServiceDesk/guide/13-governed-ai-automation-and-qualification.md)

## Chapter 18. Retrieval-augmented generation and knowledge boundaries

### Apply the boundary to recurring incidents

In the [operations companion lab](../samples/ServiceMind.ServiceDesk/guide/08-problem-change-cmdb.md), a Network Support analyst chooses a VPN incident as the anchor. The problem module compares symptom terms only among incidents currently in that specialist queue. Each proposed related record has an identifier and revision. Shared terms warrant investigation. The analyst confirms a root cause and workaround from service evidence. The evidence assistant retrieves active knowledge for the saved problem, and an optional local reranker selects among the permitted citations. Try withdrawing the cited article and rechecking the evidence before recording a known error.

## Chapter 21. Designing identity and authorisation boundaries

The [operations companion lab](../samples/ServiceMind.ServiceDesk/guide/08-problem-change-cmdb.md) applies the same principle to changes. A network analyst owns a proposed certificate change. An independent human with the Network Support queue role and `ServiceMind.ChangeReviewer` may review it. The handler checks both the displayed revision and the configuration graph fingerprint inside the transaction. Updating the gateway's criticality invalidates the old assessment. The analyst must submit another revision before the independent reviewer can approve it. Try the same operation as the owner while holding both roles, as a Payroll Support analyst, and as the delegated assistant.

The [analytics and SLA lab](../samples/ServiceMind.ServiceDesk/guide/10-analytics-sla.md) applies authorisation to aggregate queries and their training data. An enterprise analytics viewer receives tenant-wide counts and risk groups. A specialist analyst receives aggregates and a risk watchlist from the currently assigned queue. The employee sees only their own service levels. The server applies these predicates before aggregation and fitting, and the dedicated SLA manager can publish a policy only for their specialist service. The incident captures its policy version and both deadlines when opened. Later policy publication affects new incident assignments.

The service desk applies the same principle to a VPN handoff. A verified app role gives an analyst authority over a queue. On each read, write and copilot request, the server checks the ticket’s current queue. After Service Desk hands the ticket to Network Support, the earlier analyst loses access unless they also hold the destination role. Maya continues to read her own ticket. The network on-call role can acknowledge a network alert through its inbox and receives an acknowledgement record without the incident notes. [Try the queue permissions lab](../samples/ServiceMind.ServiceDesk/guide/06-queue-permissions-and-recovery.md)

Monitoring connectors receive service-specific application roles on their signed workload tokens. They can create monitoring incidents through the ingestion boundary. Two different human identities, each assigned to the specialist queue, request and review the proposed operation. The provider has its own managed-identity trust boundary, allowlist and operation ledger. An alert, diagnosis or model response carries no execution entitlement. The [calendar and remediation lab](../samples/ServiceMind.ServiceDesk/guide/11-business-calendar-integrations-remediation.md) exercises these roles.

The enterprise graph crosses VPN and Payroll ownership. A cross-service edge requires the inventory manager role and both queue assignments. A narrow specialist sees its own affected records and the number of affected items in restricted queues. Coordinated execution and independent approval require authority across both services. Discovery identities submit observations for their assigned service. Local paging acknowledgement is attributed to the authorised on-call responder. The [inventory and paging lab](../samples/ServiceMind.ServiceDesk/guide/12-inventory-discovery-paging.md) exercises these scopes.

### Protect the recommendation boundary

The monitoring workload holds a service-specific application role. Its signal code and target are bound to the monitoring event identity and checked on replay. Proposal operations derive the actor, tenant and queue from the authenticated request. The applicant owns the proposal; a unique database link associates it with one operation. Cross-service dependency coordination requires both specialist queues. Provider target permissions are explicit for each advanced recipe. The qualification dashboard uses the same scoped records and returns summary evidence rather than credentials.

[Governed automation companion lab](../samples/ServiceMind.ServiceDesk/guide/13-governed-ai-automation-and-qualification.md)

### Scope who may submit and review qualification evidence

ServiceMind records pilot observations under the tenant, environment profile, deployment identity, immutable image digest, gate and evidence version. The enterprise automation manager holds both specialist queue assignments and submits the original report’s opaque reference and SHA-256 digest. A separate enterprise automation reviewer checks the archived artefact before recording the decision. Accepted blocked and failed observations remain open. The signed fixture denies out-of-scope and wrong-tenant readers, self-review, malformed artefact digests and stale review decisions.

[Live pilot companion lab](../samples/ServiceMind.ServiceDesk/guide/14-live-pilot-qualification.md)

## Chapter 22. Governing agent identity, capabilities and human approval

In the [major incident and recovery lab](../samples/ServiceMind.ServiceDesk/guide/09-major-incident-recovery.md), the diagnosis assistant sees only incident evidence from the specialist queue and a permitted active knowledge revision. The commander records a verified diagnosis and requester guidance. A separate recovery reviewer grants authority to the fixed recipe for ten minutes. The executor rechecks the major revision, command assignment, incident revisions and citation publication. It records the approved guidance and waits for real requester confirmation. An advisory response carries no execution authority, and neither an agent nor the requesting commander can approve the run.

### A model deployment is a separate decision

In ServiceMind, the automation manager records an evaluation and binds an exact published operator article to a fixed recipe. A different, service-scoped automation reviewer may promote the evaluated model digest or revoke it. A remediation operator creates an incident-bound proposal and requests a fixed operation. A separate remediation reviewer independently approves that operation. Model selection and execution authority are separate records. Source withdrawal, graph revision, signal changes or deployment revocation invalidate stale evidence.

[Governed automation companion lab](../samples/ServiceMind.ServiceDesk/guide/13-governed-ai-automation-and-qualification.md)

## Chapter 27. Mapping the reference architecture to Azure

The optional remediation adapter uses a fixed HTTPS provider origin and an audience-specific managed identity token. The Container Apps web identity is explicitly granted the provider role and the configured CMDB target allowlists limit each service recipe. Application roles for monitoring are assigned to the sending service principals. The deployment leaves outbound execution disabled until the provider contract is qualified. The [Azure pilot runbook](../samples/ServiceMind.ServiceDesk/infra/azure/PILOT.md) lists these assignments.

A scheduled Azure collector uses a read-only identity scoped to its dedicated resource group, with a corresponding application role for inventory submission. The optional PagerDuty integration keys reside in distinct scoped Key Vault secrets. Configure actual escalation schedules and test notification recipients before enabling paging. The same [Azure pilot runbook](../samples/ServiceMind.ServiceDesk/infra/azure/PILOT.md) describes the collector and paging secrets.

### Qualify the connector before opening its capability

The Azure pilot template supports separate CMDB target lists for each advanced recipe and a production learned-model promotion flag that defaults to false. Before a pilot, configure the actual provider identity, audience, monitored resources, paging recipients and target health verification. A read-only qualification command checks recorded evidence for the expected production profile. Local signed fixtures prove the adapter protocol and authority checks; actual Azure sign-in, provider effects and managed recovery need a deployed pilot.

[Governed automation companion lab](../samples/ServiceMind.ServiceDesk/guide/13-governed-ai-automation-and-qualification.md)

### Establish the actual cloud context

Before qualification, the read-only Azure preflight explicitly binds subscription, tenant and resource group and performs an authenticated ARM read. It checks the pinned image, separate workload identities, Key Vault references, private PostgreSQL, standby configuration, application readiness and Entra registration. The application templates compile locally, and signed fixtures exercise the qualification workflow. Live provisioning, sign-in and provider execution are outside this edition.

[Live pilot companion lab](../samples/ServiceMind.ServiceDesk/guide/14-live-pilot-qualification.md)

## Chapter 28. Infrastructure as code and deployment automation

### Bind evidence to a deployed image

The pilot application template passes a deployment identity and the container image digest to the host. Every release observation stores that identity rather than relying on the current source directory. An independent review refers to a specific observation version. A later submission requires a new decision, and a new deployment or image starts a separate qualification scope. Archived command output is represented by an opaque reference and SHA-256 digest, allowing the reviewer to compare the original sanitised artefact.

[Live pilot companion lab](../samples/ServiceMind.ServiceDesk/guide/14-live-pilot-qualification.md)

## Chapter 29. Observability, diagnostics and operational recovery

Inspect the managed remediation run after the provider drops a response. The execution audit records a durable intent and reserved attempt, followed by uncertainty. Lookup of the same provider operation recovers the effect reference. The incident stays open while health is unconfirmed; a matching healthy outcome permits a transactional recovery record. A restored verification host must leave the outbound worker disabled until provider effects are reconciled. The signed local rehearsal restored the verified operation, dispatch seal and calendar assignment, with 4.78 seconds to database restart readiness and 3.40 seconds for logical restore and record verification. The [recovery evidence](../samples/ServiceMind.ServiceDesk/benchmarks/pilot-local/recovery-integrations-release.json) records these timings, and the [calendar and remediation lab](../samples/ServiceMind.ServiceDesk/guide/11-business-calendar-integrations-remediation.md) reproduces the run.

A P1 alert and its paging intent commit together. The leased executor reserves an attempt before network access. A correlated accepted response records provider API acceptance. A missing response or expired lease retains the original key for investigation. During restore, unrecorded effects may still exist externally. Inspect original paging keys with outbound effects disabled before enabling the restored host. In the signed local rehearsal, database restart readiness took 4.77 seconds and logical restore verification took 3.85 seconds. The restored host retained reviewed discovery, dependency links and both accepted and uncertain paging states. The [recovery measurements](../samples/ServiceMind.ServiceDesk/benchmarks/pilot-local/recovery-inventory-paging.json) record this run, and the [inventory and paging lab](../samples/ServiceMind.ServiceDesk/guide/12-inventory-discovery-paging.md) reproduces it.

### Restore model and action provenance

The Automation module persists the model evaluation and the independent deployment version, including the model and corpus digests. A proposal captures the published knowledge revision, incident and target revisions, graph fingerprint and monitoring signal. A durable link connects it to the single remediation run. Recovery retains these records for inspection. Disable outbound connectors on a verification-only restore and reconcile any original externally dispatched operation keys before resuming effects.

The recorded signed local rehearsal restored the completed VPN and Payroll operations, linked proposals, model evaluation results and active deployment decisions. PostgreSQL restart readiness took 4.77 seconds, and the logical dump, restore and signed application checks took 3.72 seconds on the isolated fixture. The [recovery evidence](../samples/ServiceMind.ServiceDesk/benchmarks/pilot-local/recovery-automation.json) holds the full record.

[Governed automation companion lab](../samples/ServiceMind.ServiceDesk/guide/13-governed-ai-automation-and-qualification.md)

### Measure recovery around a real fault

In a deployed pilot, run the recovery probe for a known verified synthetic incident while the approved replica or managed database fault occurs. Record readiness, signed marker reads and timestamps, then correlate them with Azure operation evidence. An uninterrupted probe sequence still needs evidence that the planned operation happened. Check point-in-time restore using two markers positioned around the requested recovery point and a separate verification deployment with outbound paging and remediation disabled. The signed local rehearsal recovered PostgreSQL readiness in 4.84 seconds and verified logical restore in 4.06 seconds, retaining the independent pilot-evidence review history.

[Live pilot companion lab](../samples/ServiceMind.ServiceDesk/guide/14-live-pilot-qualification.md)

## Chapter 30. Reliability, security and production readiness

### Rehearse recovery for the service desk

The sample's production check runs the web role against PostgreSQL with signed test identities. The local rehearsal measures authenticated incident and knowledge reads alongside payroll lookup writes. It stops PostgreSQL, observes the readiness probe fail, then checks that the same web process reconnects. It also restores a logical backup into a separate database and starts a second host on it. The restored host must preserve the original VPN deadline, queue restrictions, the withdrawn citation and an equipment approval and receipt.

In the recorded run using Sinew 1.0.0, all 225 requests succeeded at a scheduled 15 per second and the 95th-percentile latency was 18 milliseconds. The process reached a healthy readiness probe 2.84 seconds after the database stop completed. The dump, restore and verification took 2.17 seconds. An earlier release-candidate run is retained alongside this record. Use these loopback observations, kept in the [recorded local evidence](../samples/ServiceMind.ServiceDesk/benchmarks/pilot-local/README.md), to compare future runs with the same workload and database size.

Use the local evidence to decide what the Azure exercise still has to prove. Compare a process reconnect with a managed standby promotion. A point-in-time restore also needs a pre-restore marker and a later marker so the team can tell which committed work the new server contains. Azure timings and live Entra verification belong with the deployed release record. [Run the local rehearsal](../samples/ServiceMind.ServiceDesk/guide/06-queue-permissions-and-recovery.md) · [Review the Azure pilot design](../samples/ServiceMind.ServiceDesk/infra/azure/PILOT.md)

For another restored state, run the [problem, change and CMDB lab](../samples/ServiceMind.ServiceDesk/guide/08-problem-change-cmdb.md) and the signed PostgreSQL recovery suite. The change module commits its current state, exact terms, dependency impact snapshot and audit entry together. Verify that a rolled-back change still has its original independent approval and earlier submitted assessment after restoration. Confirm that the Payroll Support analyst cannot read the recovered VPN change. The test uses manually recorded implementation and rollback evidence, so it establishes persistence of the decision history. Live provider reconciliation and managed database failover have their own acceptance evidence.

Repeat the [major incident and recovery lab](../samples/ServiceMind.ServiceDesk/guide/09-major-incident-recovery.md) with execution paused. After approval, stop the web host and restart with two enabled web executors. The due-run index and locked transaction allow each executor to claim a different row. Verify one workflow-attributed guidance change per target, and keep the major incident in monitoring while one requester has still to confirm recovery. Restore the database after the second confirmation and check the completed run, blocked stale-evidence runs, public update and private audit history. The recovered application must continue to refuse callers outside its specialist queue.

The [analytics and SLA lab](../samples/ServiceMind.ServiceDesk/guide/10-analytics-sla.md) adds the original service-level contract to the restored evidence. Publish a new policy, then check a case under its earlier version. The upgrade backfills existing cases with their recorded response deadline and a resolution baseline based on original impact. The signed local restore checked the new assignment and the aggregate count in the recovered database. Keep the opened-cohort definition and query authorisation stable when validating future read projections.

Business-clock policies bind an immutable working calendar, including holidays and a named time zone. The incident captures UTC response and resolution due times at creation. Existing targets survive policy changes, handoff and escalation. Managed remediation adds independent approval, exact evidence, target exclusion and provider health as separate release gates. Qualify the provider, monitor connector and live Entra identities before enabling real effects. The [calendar and integration lab](../samples/ServiceMind.ServiceDesk/guide/11-business-calendar-integrations-remediation.md) shows these bindings and gates.

Cross-service dependency impact informs the assessed graph while scoped projections protect configuration detail. Discovery reports remain observations until a review commits the corresponding configuration update. The paging adapter separates authorised local acknowledgement from provider API acceptance and retains uncertain dispatch for investigation. The [enterprise inventory lab](../samples/ServiceMind.ServiceDesk/guide/12-inventory-discovery-paging.md) shows this separation.

### Evaluate both a prediction and its execution policy

ServiceMind gates learned recipe promotion on independent evaluation, a minimum precision and coverage, comparative accuracy and abstention on out-of-scope action instructions. The execution boundary revalidates a fixed recipe and exact article, model deployment, target and graph state. In production the host must expressly permit learned model promotion. Qualify representative red-team and real-outcome cases, role assignments and actual provider health before selecting the production configuration.

[Governed automation companion lab](../samples/ServiceMind.ServiceDesk/guide/13-governed-ai-automation-and-qualification.md)

### Qualify each external capability

The deployment-bound qualification workspace contains eleven release gates covering infrastructure, identity, authorisation, two paging services, two remediation services, scalability, application recovery, database failover and point-in-time restore. Human reviewers inspect the original test evidence and independently record their decision. The read-only provider checks correlate the actual PagerDuty alert key and resolved status with the accepted local lifecycle, and the managed remediation operation with its exact target, recipe and health receipt. A live release also needs recipient confirmation, provider audit, actual target observation and cloud recovery evidence.

[Live pilot companion lab](../samples/ServiceMind.ServiceDesk/guide/14-live-pilot-qualification.md)

## Chapter 33. Measuring application and workflow performance

Run the [analytics and SLA lab](../samples/ServiceMind.ServiceDesk/guide/10-analytics-sla.md) to measure a different workload. The recorded signed PostgreSQL test seeded 12,729 incident records. Across 150 dashboard and prediction requests at ten requests per second, all succeeded with 193 ms p95. Per-route observations distinguish the broad ninety-day dashboard from filtered service and predictive queries. The synthetic held-out evaluation of matured deadlines and the analytics timings use the same retained dataset. The local result gives a reproducible baseline for investigating query cost. Confirm workload, dataset and capacity targets in the deployed environment. The [recorded analytics measurements](../samples/ServiceMind.ServiceDesk/benchmarks/pilot-local/README.md) hold the full results.

The integration load scenario reads calendar and policy history, monitoring receipts and remediation operation summaries under a scoped signed identity. In the recorded signed Release rehearsal, all 150 requests succeeded at ten per second, with median 8 ms and p95 22 ms. The analytics comparison used 12,732 incidents and achieved 248 ms p95, as the [raw integration measurements](../samples/ServiceMind.ServiceDesk/benchmarks/pilot-local/load-integrations-release.json) show. The scenario measures HTTP latency separately from the time to achieve verified provider health. The predictive recovery experiment abstains on calendar-bound and monitoring-origin cases until those cohorts have comparable data. Their observed SLA breaches still count. Reproduce the integration workload with the [calendar and integration lab](../samples/ServiceMind.ServiceDesk/guide/11-business-calendar-integrations-remediation.md).

The inventory and paging increment measures a populated connected graph, keyset-paginated observations, signed batch ingestion and a retained cohort of critical paging events. Record read latency separately from provider drain time, and account for distinct delivered keys against the accepted alert cohort. The recorded signed Release rehearsal used 485 configuration items and 482 relationships, with 480 items in one transitive impact. All 150 inventory reads succeeded at 13 ms p95 and all 150 paging reads at 7 ms p95. Two leased executors drained 40 distinct critical pages at one provider attempt per key in 3.53 seconds, including host startup with a 100 ms fixture delay. Check the [recorded workload and drain evidence](../samples/ServiceMind.ServiceDesk/benchmarks/pilot-local/README.md), then reproduce the experiment with the [inventory and paging lab](../samples/ServiceMind.ServiceDesk/guide/12-inventory-discovery-paging.md).

The recorded automation comparison uses a separate 18-case held-out accuracy set per service and four additional mixed-instruction policy cases per service. The baseline classified sixteen of eighteen VPN cases and sixteen of eighteen Payroll cases correctly. The learned classifier achieved eighteen of eighteen in each service, issuing twelve correct recommendations and six correct abstentions per service. Both engines abstained on all eight additional safety cases. Evaluation and persistence took 35.24 ms for VPN and 8.04 ms for Payroll in the local application rehearsal. [VPN evaluation](../samples/ServiceMind.ServiceDesk/benchmarks/pilot-local/model-evaluation-vpn.json) · [Payroll evaluation](../samples/ServiceMind.ServiceDesk/benchmarks/pilot-local/model-evaluation-payroll.json).

The signed PostgreSQL workload measured 150 catalogue and qualification reads at ten per second on a graph containing 488 configuration items and 482 dependencies. All requests succeeded at 28 ms p95. A separate five-per-second six-second workload generated thirty proposals against distinct triaged Payroll monitoring incidents. All thirty produced the expected learned recipe and durable response, at 46 ms p95. Proposal time includes persistence and the current assessment. Model accuracy and proposal latency are separate from authorised provider execution and verified recovery. [Read observations](../samples/ServiceMind.ServiceDesk/benchmarks/pilot-local/automation-load.json) · [Proposal observations](../samples/ServiceMind.ServiceDesk/benchmarks/pilot-local/automation-proposals-load.json).

### Measure the qualification projection

The recorded signed PostgreSQL rehearsal loaded 202 release evidence versions across eleven gates, with twenty history entries for each of ten gates and two actual rehearsal submissions. A scoped enterprise automation manager made 150 qualification reads at ten requests per second. All succeeded, with median 12 ms, p95 30 ms and p99 47 ms. The reviewed passing gate and accepted blocked outcomes remained distinct. It measures only the local governance workload, not cloud throughput or managed recovery.

[Live pilot companion lab](../samples/ServiceMind.ServiceDesk/guide/14-live-pilot-qualification.md)

## Chapter 34. Scaling event consumers and AI workloads

The [analytics and SLA companion lab](../samples/ServiceMind.ServiceDesk/guide/10-analytics-sla.md) demonstrates a query-side workload with its own cost drivers. The database computes exact aggregates for a permission-scoped interval. The predictive query limits its historical sample per service and priority and orders a bounded active-case sample by deadline. It reports coverage and abstention to the analyst. Time-split model evaluation is bounded independently. Observe per-route latency and database connection use before choosing additional web capacity, read projections or an independently scheduled forecasting job. Re-run the scope and deadline checks after changing how the projections are computed.

Multiple remediation executors claim due rows with a time-bounded lease. The worker holds no database transaction over the provider request. On lease expiry, a replacement executor looks up the original operation before any attempt. Scale against the provider capacity and outstanding health checks, and verify competing replicas with the same operation ledger. In the [remediation lab](../samples/ServiceMind.ServiceDesk/guide/11-business-calendar-integrations-remediation.md), two executors compete for one leased run.

Paging workers select due intents through time-bounded leases and skip-locked PostgreSQL selection. A stale dispatch lease records uncertainty and prevents another trigger. Explicit provider rate limits determine bounded retry timing. The original incident key connects accepted triggers and subsequent actions. Scale executors against provider limits and retain a ledger of accepted and unclear effects. The [paging lab](../samples/ServiceMind.ServiceDesk/guide/12-inventory-discovery-paging.md) shows leased dispatch and rate-limited retry.

### Bound inference and proposal persistence

The Automation module trains its versioned recipe classifier locally at startup. Proposal calculation is bounded to a service-specific recipe set, avoiding a network model dependency in the action path. The evaluation operation is limited to 20 per service per hour and proposal creation to 60 per service per minute. Scoped catalogue and qualification projections expose recorded evidence. The local capacity exercise includes distinct triaged incidents, a controlled request rate and validation of the returned recipe as well as latency.

[Governed automation companion lab](../samples/ServiceMind.ServiceDesk/guide/13-governed-ai-automation-and-qualification.md)

### Qualify the release by workload and deployment

The qualification projection bounds history per gate and requires the enterprise automation role with both specialist queues. It is measured separately from provider dispatch and from the service desk and analytics requests. The pilot release procedure records the exact image digest and deployment, configuration posture, defined workloads, external provider results, and recovery observations for independent review. Capacity changes should be checked against those same acceptance observations.

[Live pilot companion lab](../samples/ServiceMind.ServiceDesk/guide/14-live-pilot-qualification.md)
