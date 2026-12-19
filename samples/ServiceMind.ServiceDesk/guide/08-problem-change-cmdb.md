# Investigate a problem and govern a change with the CMDB

Use the [React workspace](07-workspace.md) in the local ServiceMind demo. The three operations modules use the same HTTP API, Sinew 1.0.0 dispatch, caller context and SQL transaction implementation as the incident and knowledge modules. The production profile uses PostgreSQL and the same authorization checks.

## 1. Correlate recurring reports

1. As Maya, report two VPN incidents with related symptoms, such as “Gateway certificate expired during sign-in” and “Gateway certificate expired for remote access”.
2. As the Service Desk analyst, hand off both incidents to Network Support. The incident owners retain access to their own records.
3. As Network Support analyst, open **Problem management**. Choose an anchor incident and select **Find related incidents**. The assistant compares terms in up to 100 recent incidents already assigned to the same specialist queue. The result shows matching terms and incident revisions. Repeated terms suggest a relationship that an analyst must investigate.
4. Select both incidents and enter a problem title. Open the problem. Record the root cause and workaround after verifying them. The application retains those exact incident references and revisions and a separate problem history.
5. Publish an operator knowledge article about gateway certificate renewal as Oliver. Return to the problem and choose **Find cited guidance**. The advice cites an active article revision. Withdraw the article and recheck the evidence to observe abstention if no other article matches.

## 2. Establish configuration evidence

1. As Network Support analyst, open **Configuration items**. Register a VPN gateway as infrastructure with high criticality and a remote access portal as a critical service.
2. Open the portal and add a dependency on the gateway. Open the gateway again. Its impact includes the portal, because the portal depends on it. The risk is high because a critical component is affected.
3. Try adding the portal as a dependency of the gateway. The operation returns HTTP 409 because the resulting graph would contain a cycle.
4. Switch to Payroll Support and try opening the gateway ID. Verify that the API returns 404 and that the VPN inventory is unavailable to the payroll queue. An employee has no specialist inventory access.

## 3. Plan, authorize and record a change

1. As Network Support analyst, open **Change management** and create a draft against the gateway and the problem. Supply an implementation plan, rollback plan and a maintenance window of at most 24 hours.
2. Submit for review. The application saves the risk, a fingerprint of the current service graph and the exact terms. It retains a version snapshot and audit entry with each transition.
3. As the Network change reviewer, open the change. Review the affected components and the proposed rollback. The `ServiceMind.ChangeReviewer` role is required alongside the corresponding specialist queue role. The change owner cannot approve their own change even if they hold both roles.
4. Before approving, let the analyst update the gateway criticality. Try approving the old assessment. The API returns HTTP 409. Refresh to see the changed evidence. The owner revises and submits the terms again, which clears the old approval and captures a new assessment.
5. The independent reviewer approves the new revision. The owner can record implementation start only during the approved window, with the same graph fingerprint and no overlapping approved or active change for the service. Record verified completion or verified rollback with an evidence note. The new module records operator work and outcomes. It has no infrastructure execution tool.
6. Open the review history to inspect earlier terms, assessment risk and approval. Resolve the problem after independently verifying the resolution evidence.

## 4. Inspect the implementation

| Module | Persisted boundary | Security and consistency |
| --- | --- | --- |
| Problems | `ops_problems`, `ops_problem_incidents` | Same-tenant and specialist-queue incident references checked at creation, with revision and current visibility checks |
| CMDB | `ops_ci`, `ops_dependencies` | Same-service dependency validation, cycle prevention, bounded graph traversal and optimistic revision checks |
| Changes | `ops_changes`, `ops_change_versions` | Owner and independent reviewer checks, exact revision, graph fingerprint, window and overlap validation |
| Audit | `ops_activity` | Each accepted state transition and version snapshot committed with the state in the same SQL transaction |
| Evidence assistant | Active knowledge revisions and configuration records | Just-in-time permission checks, bounded retrieval, revalidation of record revision and graph fingerprint after optional reranking |

The risk policy classifies a critical component or five or more affected items as high risk. A medium or high criticality component or multiple affected items produce medium risk. Other assessments are low risk. The graph fingerprint conservatively covers the service inventory and dependencies, so any recorded service configuration edit requires a fresh assessment before approval or implementation. Configuration retirement requires removal of its dependency links first.

The companion supports VPN and payroll service boundaries, up to 500 configuration items per service and up to 20 outgoing dependencies per item. The lists show recent records and support direct lookup by identifier. Production inventory discovery, cross-service dependency governance, larger graph partitions, a labelled model evaluation and live change execution connectors remain future qualification work.

## Verify

Run the [workspace verification](07-workspace.md#verify-the-react-workflow) to exercise browser and API workflows. The three operations scenarios cover correlation, article withdrawal, dependency cycle rejection, tenant and queue isolation, stale review, independent approval, overlapping schedules, manual completion, rollback, cancellation and mobile navigation.

Run [the signed PostgreSQL integration and recovery suite](../../../docs/servicemind/LOCAL-PRODUCTION-VERIFICATION.md) with `-VerifyLocalRecovery` for the same persistence and permission boundaries using signed test users. The script also checks the retained problem and change records and graph after restoration.

On 17 December 2026, all nine workspace scenarios passed using the Windows Release host and the packaged Linux container. The signed integration suite passed, including restoration of the problem, change versions and dependency graph with the original permission checks. The mixed service desk workload completed 225 of 225 requests at 15 ms p95. Readiness returned 2.75 seconds after the local PostgreSQL restart procedure began, and logical backup and application-level restore verification completed in 2.31 seconds. [Raw load and recovery observations](../benchmarks/pilot-local/README.md)

These tests used synthetic data, the deterministic correlation and risk policies, and the rules-based evidence ranker. The optional local model adapter can rerank permitted articles. Actual Entra browser sign-in and cloud failover remain Azure pilot gates.
