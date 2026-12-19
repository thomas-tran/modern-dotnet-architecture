# ServiceMind production implementation plan

**Status** · The application is in local integration. Provider qualification, a deployed pilot and production release evidence are pending.

## Service desk release path

Qualify ServiceMind as a standalone internal service desk for one Entra tenant. Use the deployed application and its test record as the source for the ebook labs. Ship increments behind service and role boundaries. Keep technical sign-off independent of the publishing schedule.

The operations modules add problem records, service-scoped configuration items and dependencies, and versioned change approvals. Assign `ServiceMind.ChangeReviewer` together with the specific Network Support or Payroll Support queue role to independent reviewers. The application checks the exact terms, current dependency assessment and window before recording implementation. Qualify inventory ownership, cross-service dependencies, graph sizing, live reviewer assignments, evidence retention and change execution integrations in the pilot. [Operations lab](../../samples/ServiceMind.ServiceDesk/guide/08-problem-change-cmdb.md)

Major incident commanders and independent recovery reviewers require their corresponding specialist queue and `ServiceMind.MajorCommander` or `ServiceMind.RecoveryReviewer` role. The recovery worker runs in the web replicas and executes a bounded local-data recipe using serializable transactions, locked due rows and recorded approval expiry. Qualify live paging and public communications, replica scaling, directory session freshness, work backlog, escalation and operator recovery before enabling any external execution connector. [Major incident lab](../../samples/ServiceMind.ServiceDesk/guide/09-major-incident-recovery.md)

Assign `ServiceMind.AnalyticsViewer` for tenant-wide aggregate dashboards and `ServiceMind.SlaManager` with a specialist queue for policy publication. The production-profile model is an interpretable conditional recovery survival estimate. Scope aggregation and model observations before calculation; cap the prediction sample and withhold unsupported estimates. Validate business calendars, analytics query capacity, retention, privacy, calibration and drift under pilot workload. [Analytics and SLA lab](../../samples/ServiceMind.ServiceDesk/guide/10-analytics-sla.md)

| Boundary | Production design | Evidence required before live use |
| --- | --- | --- |
| Web and data | Run stateless ASP.NET Core web replicas and a separate fulfilment worker. PostgreSQL owns tickets, article versions, publication and audit. Deploy schema changes through a dedicated migration job. Separate the migration identity from the runtime writer. | Exercise compatible rolling deployment and rollback, a backup restore and a real failover. Prove ownership and grants against the deployment. |
| Sign-in and queue access | Admit the configured single Entra tenant. Scope employee incident reads to the owner. Support and on-call roles apply to named queues. Separate payroll status, knowledge publication and equipment dispatch permissions. | Qualify live Entra sign-in, publisher permissions, revocation and cookie anti-forgery. Preserve the signed fixture that proves the source queue loses access on handoff. |
| Knowledge search | Index terms in PostgreSQL in the same transaction as publication. Filter by tenant, service, audience and active revision before ranking. Store the exact article revision in drafts and resolve it again on every read. Keep private guidance out of requester drafts and keep resolved content out of response caches. | Inspect query plans with the pilot corpus, exercise publication and withdrawal under load, and test access and stale draft behaviour through the deployed ingress. Profile management, search and draft reads as separate workloads. |
| Analyst assistance | Use extractive guidance with a versioned citation and manual review. Keep inference off the path for intake, escalation and handoff. The production profile uses the deterministic ranker. The optional companion reranker selects among permitted candidates in a local fixture. | Compare a pinned model with the rules baseline on held-out VPN and payroll cases before enabling inference in a live tenant. Record unsupported advice, abstentions, edits, latency and cost. Approve the model endpoint, egress, input policy, budget and failure handling. |
| Service desk operations | Qualify the live escalation channel and its acknowledgement path. Set real service calendars and retention. Keep audit records for article publication, incident changes and draft evidence. | Run a pager drill, verify escalation during provider failure, test retention and redaction, and measure queue age and response deadlines. |
| Capacity and recovery | Measure request latency, DB connections and queue growth with synthetic volume before adding services or enabling model calls. Scale web and workers independently. | Measure at twice the agreed peak and record recovery evidence against the proposal’s 99.9% availability, 15-minute recovery point and four-hour recovery time targets. |

Once these gates pass, pilot the VPN, payroll and equipment workflows with a designated support team. Collect confirmed outcomes and operator effort before expanding service coverage. Add the deployed decisions and re-runnable evidence to the corresponding ebook labs.

The [dedicated Azure pilot](../../samples/ServiceMind.ServiceDesk/infra/azure/PILOT.md) starts with synthetic data, a Consumption web app and private PostgreSQL. It deploys the service desk sample, which has no onboarding routes, while the onboarding worker integrations are qualified separately.

## Onboarding outcome

An employee signs in with Microsoft Entra, submits an Inventory onboarding request, and confirms the plan. An assigned reviewer approves the exact version they saw. ServiceMind then arranges GitHub repository access, team tools, a developer desktop, a temporary database, and training. The employee can see which tasks are ready, which need action, and what ServiceMind is still waiting for.

A contractor can present signed evidence from an approved training issuer and disclose only course completion. If the employee cancels, ServiceMind accounts for every original task and distinguishes resources released, shared access preserved, and work still under investigation.

The onboarding pilot covers one Entra tenant, one engineering team, one GitHub team, one desktop pool, one isolated database server, and one Moodle course. Keep the existing offline demo available for readers and demonstrations.

## Systems and the decisions they own

| Capability | Proposed system and behaviour | Evidence required for the pilot |
| --- | --- | --- |
| Sign-in and review | Microsoft Entra app registration and roles. ServiceMind also checks who owns a plan and which reviewer is assigned to it. The assistant can read a specifically delegated plan. Approval requires the assigned human reviewer and the current plan revision. | A correct reviewer can approve and recover a lost response. Stale reviews, another tenant and direct assistant approval are rejected. |
| GitHub repository access | A GitHub App adds the employee to a configured team that already has access to the intended repository. An approved mapping links the Entra account to a GitHub username. An existing membership is preserved and an invitation waiting for acceptance remains pending. | Check access using a test member, including the configured GitHub team's repository permissions. Check that cancellation preserves membership that existed earlier. |
| Team tools | Add direct membership in a designated Entra group. Platform administrators decide what that group grants. ServiceMind accepts group mappings from deployment configuration. | Verify membership and access to the expected team tool with a pilot account. |
| Developer workspace | Azure Virtual Desktop. Use a pre-provisioned pooled developer desktop and a separate Entra group assigned to its desktop application group. ServiceMind grants access to that desktop. The platform team maintains images, network, licensing and pool capacity. | Sign in to the provisioned desktop using the test employee and verify that the correct desktop launches. |
| Temporary database | Azure Database for PostgreSQL Flexible Server on an isolated resource server. Create one database using the original operation ID, grant access to the approved identity, and record expiry. The application database lives separately. | Connect as the employee, verify database permissions, simulate a missing reply, and release the exact database on expiry or cancellation. |
| Training | **Moodle LMS** is the proposed system. Assign the selected course and check completion separately. For a contractor using portable evidence, verify their SD-JWT presentation with SdJwt.Net and associate it with their account and current plan revision. | An assignment leaves gated tasks waiting. Moodle completion or a current verified contractor receipt unlocks only the appropriate tasks. Prove rejection of an expired or repeated presentation. |

Azure Virtual Desktop uses an application group to publish a desktop. An Entra group can be assigned access to that application group. ServiceMind manages membership. The desktop service operates the hosts. [Azure Virtual Desktop access](https://learn.microsoft.com/en-us/azure/virtual-desktop/delegated-access-virtual-desktop)

Use course-scoped Moodle permissions and approved account mappings. The pilot verifies enrolment and course completion against the installed Moodle version. [Moodle external services](https://moodledev.io/docs/5.2/apis/subsystems/external) · [SD-JWT specification](https://www.rfc-editor.org/rfc/rfc9901.html)

## How the application fits together

Use the existing .NET 10 application and Sinew slices for submission, review, approval, progress and cancellation. Deploy the web entry point and worker as separate Azure Container Apps. The web entry point can record the approval. Only the worker receives the provider credentials needed to act on it. The application keeps one cohesive set of domain rules and verified transitions.

```mermaid
flowchart TB
    Employee[Employee or reviewer] --> Web[ServiceMind web app]
    Entra[Microsoft Entra] --> Web
    Web --> PG[(Application PostgreSQL)]
    PG --> Relay[Worker relay]
    Relay --> Bus[Azure Service Bus]
    Bus --> Work[Fulfilment worker]
    Bus --> History[Independent timeline and notification handlers]
    Work --> GitHub[GitHub team access]
    Work --> Groups[Entra groups for tools and developer desktop]
    Work --> TempDB[Temporary Azure PostgreSQL databases]
    Work --> Training[Moodle enrolment and completion]
    Work --> PG
    History --> PG
    Groups --> Desktop[Azure Virtual Desktop]
```

1. **Record the decision.** PostgreSQL commits the approved plan revision, the decision receipt and the outgoing work together. Priya can get her original result when a reply is lost.
2. **Deliver independently.** Sinew sends fulfilment instructions through the broker and gives Timeline and Notifications their own deliveries. RabbitMQ is the local integration transport. Azure Service Bus is the deployment target.
3. **Track each effect.** Each task retains an operation identifier and the provider result. If a reply is missing, the worker looks up the original operation or retries with the same identity.
4. **Respect current prerequisites.** GitHub and desktop access wait for completion evidence. Contractor database creation has the same prerequisite. The worker checks authority and evidence at the relevant step. Recording a training assignment never creates completion evidence.
5. **Apply cancellation precisely.** Release databases ServiceMind created after confirming the matching operation and database. Preserve existing or shared GitHub and Entra access. For the first release, any shared grant withdrawal goes through the operator’s offboarding procedure until shared ownership checks have been validated.

The production pilot keeps one fulfilment executor per database and measures its workload. It can scale the web entry point independently. The existing Native AOT experiment remains a separate eligibility benchmark. Qualify parity and measured performance before moving any production dependency to Native AOT. [Service Bus queues and topics](https://learn.microsoft.com/en-us/azure/service-bus-messaging/service-bus-queues-topics-subscriptions) · [Container Apps managed identity](https://learn.microsoft.com/en-us/azure/container-apps/managed-identity)

## Delivery sequence

| Stage | Work | Gate |
| --- | --- | --- |
| 1. Agree the pilot | Confirm ownership, environment, target resources, entitlement policy, expiry and approver groups. Document the task mapping with the people responsible for each system. | Every task has an owner, a configured target, an observable success condition and a cancellation rule. |
| 2. Prove the workflow locally | Run separate web and worker processes with PostgreSQL and RabbitMQ. Use signed test identities and a separate provider fixture. Exercise staff and contractor plans from submission to completion, then recover after interruption. | Fresh run proves all five outcomes, reviewer and tenant rejection, broker recovery, repeated approval and broker delivery, SD-JWT replay protection, cancellation, expiry and process restart. |
| 3. Qualify each provider | Use a pilot GitHub team, Entra groups, AVD pool, dedicated PostgreSQL resource server and Moodle course. Run one allowed and one denied or out-of-scope case for each connector. | Verify the real effect under the intended service identity. Capture provisioning delay, membership or data access, exact cleanup and the evidence left for support. |
| 4. Deploy an Azure pilot | Use Bicep for web, worker, migration job and Service Bus configuration. Use private database connectivity, managed identities, Key Vault references, protected CI/CD and Azure Monitor. Preview the deployment before creating resources. | Reviewed preview, approved environment and cost limit, verified tenant sign-in, least-privilege data-plane tests, successful migration and end-to-end acceptance through the Azure URL. |
| 5. Release to production | Rehearse compatible rollout and rollback, rebuilding a delayed projection, provider timeout recovery, database restore and support handoff. Agree monitored service objectives based on test results. | The release owner approves the runbook, alerts, retention and backup strategy. A small team completes onboarding and support can reconcile every outstanding task. |

## Inputs before real provisioning

Provide the Azure tenant, subscription, resource group and intended region, plus the current or planned Container Apps and networking environment. Confirm the GitHub organisation, repository, automation team and App installation, the tools group, the dedicated AVD group and application group, the temporary database server, and the Moodle site and course. Share identifiers and endpoints only. Store keys, tokens and connection secrets in the approved secret store.

Confirm whether the proposed Moodle pilot should use an existing instance or a new one. For each cohort, agree how an Entra identity is linked to GitHub and Moodle. For contractor credentials, identify the training issuer and establish how a verified subject maps to an enrolled account.

## Verification status

Both staff and contractor flows passed locally with separate web and worker processes, PostgreSQL, Sinew and RabbitMQ. The staff flow used the Moodle REST connector against a local fixture. The contractor flow used a separately issued, signed SD-JWT. The [local verification guide](LOCAL-PRODUCTION-VERIFICATION.md) covers the tested cases and the command to repeat them.

The next stage qualifies the actual provider effects using pilot targets and service identities. Azure deployment starts once the pilot environment and resource mappings are agreed.

## Calendar and integration production gates

- Publish and review tenant-specific working hours, holidays, clock conventions and service policy versions. Confirm SLA contract interpretation with the pilot owner.
- Assign the two monitoring application roles to the specific authenticated workload identities. Qualify event volume, provider health accuracy, replay and tenant/target restrictions.
- Qualify the production remediation adapter with a dedicated managed identity, exact service and target allowlist, independently reviewed recipes and idempotent operation ledger. Exercise operation loss, status reconciliation, unhealthy results, changed evidence, expiry, conflicting identities and provider failure.
- Verify outstanding operations against provider evidence before enabling workers after database restore. Collect queue age, attempt counts, unknown operations, outcome latency and human intervention outcomes under pilot load. Measure new calendar and monitoring cohorts separately before permitting prediction estimates.
- Use the [companion lab](../../samples/ServiceMind.ServiceDesk/guide/11-business-calendar-integrations-remediation.md) and [Azure pilot](../../samples/ServiceMind.ServiceDesk/infra/azure/PILOT.md).

## Enterprise inventory and paging release gates

- Qualify Azure collectors with dedicated application roles and Reader on their intended resource groups. Review the configuration boundaries and collector observation retention.
- Confirm cross-service ownership, exact action authority, independent approval and graph scale. Re-evaluate pending decisions after dependency changes.
- Configure distinct PagerDuty routing keys through Key Vault for designated test services. Verify external notification schedules, local responder identity, acknowledgement and resolution delivery, limits and ambiguous receipt investigation.
- Restore with external paging and remediation disabled. Reconcile outstanding paging correlation keys and provider operations before enabling effects. [Companion lab](../../samples/ServiceMind.ServiceDesk/guide/12-inventory-discovery-paging.md).

## Advanced automation release gates

- Assign distinct AutomationManager and AutomationReviewer identities with the appropriate queue roles. Remediation operator and independent remediation reviewer roles remain the execution authorities.
- Qualify each fixed recipe and target with its own provider allowlist. Test wrong tenant, signal, operator, incident and graph revision, revoked model deployment, withdrawn article and ambiguous provider outcome. Verify exact provider identity and health for each allowed action.
- Run an independently labelled representative comparison against the rules baseline, including distribution shift and unsafe instructions. Review precision, coverage, abstentions, outcome and resource observations before enabling production learned-model promotion.
- Review the service-scoped qualification evidence and resolve ambiguous receipts with the intended provider owner. Rehearse restore with outbound effects disabled and inspect retained model editions, evidence bindings and proposal links. [Companion lab](../../samples/ServiceMind.ServiceDesk/guide/13-governed-ai-automation-and-qualification.md).

## Live pilot qualification evidence

Record the eleven required deployment, identity, security, paging, remediation, scalability and recovery gates against the exact deployed image and deployment identity. Enterprise automation managers submit sanitized evidence references and hashes; independent enterprise automation reviewers compare the source artifacts and record decisions. A blocked or failed outcome remains an open release gate after acceptance of the evidence. Configuration evidence, device sign-in, actual recipient confirmation, provider effects, load and managed recovery each require the associated observations.

Current live qualification blocker (18 December 2026 UTC). The cached Azure trial tenant was rejected by Entra with AADSTS90002. No dedicated pilot endpoint or live provider credentials were established. The local signed rehearsal can verify the review and persistence boundaries. Actual managed standby failover, point-in-time restore and provider effects require the newly authenticated dedicated pilot. [Pilot lab](../../samples/ServiceMind.ServiceDesk/guide/14-live-pilot-qualification.md).
