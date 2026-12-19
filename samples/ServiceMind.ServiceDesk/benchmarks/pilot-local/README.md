# Local service desk pilot rehearsal

The 16 December 2026 run used Sinew 1.0.0-rc.2, .NET SDK 10.0.116, Node.js 22.14.0, Docker Desktop Linux containers with PostgreSQL 17.6 and RabbitMQ 4.1.8, and the Windows Release web and worker. The caller used a signed synthetic employee token. Run the [queue and recovery lab](../../guide/06-queue-permissions-and-recovery.md) to repeat the exercise with the current companion.

The driver scheduled 15 requests per second for 15 seconds. The 225 responses comprised 150 reads and 75 payroll lookup writes. All succeeded. The measured median, p95 and p99 were 4 ms, 23 ms and 31 ms. The runner reached the host over loopback using a small synthetic dataset. [Raw HTTP observations](load.json)

The recovery timer began after the PostgreSQL stop completed and covered the unavailable readiness probe, container startup, and the next healthy probe. This took 2.77 seconds. The logical restore timer covered the dump, creation of a separate database, restore, and application-level verification. This took 2.03 seconds. The rehearsal checks preserved records and permissions. It does not measure an Azure service’s recovery point or standby failover time. [Recovery timings](recovery.json)

## Sinew 1.0.0 rerun

The 17 December 2026 rerun used the stable package set and the same request schedule and synthetic workload. All 225 requests succeeded with 5 ms median, 18 ms p95 and 38 ms p99. The PostgreSQL restart readiness interval was 2.84 seconds and the verified logical restore took 2.17 seconds. These are local observations from individual runs, with no claim about relative package performance. [Stable release HTTP observations](load-sinew-1.0.0.json) · [Stable release recovery timings](recovery-sinew-1.0.0.json)

## Problem, change and CMDB increment

The 17 December 2026 operations increment used the same 15 requests per second for 15 seconds on the Windows Release host with PostgreSQL and RabbitMQ containers. All 225 mixed service desk requests succeeded at 15 ms p95. The restart readiness interval was 2.75 seconds and backup and logical restore verification completed in 2.31 seconds. Restoration checked the problem's linked incidents, retained independent change approval and rollback snapshots, CMDB dependency impact and cross-queue rejection. The workload measures the existing desk routes, while the new module behavior is covered by the signed integration and browser scenarios. [Operations HTTP observations](load-operations.json) · [Operations recovery timings](recovery-operations.json)

## Major incident recovery increment

The 17 December 2026 recovery increment used Sinew 1.0.0 and the same local request schedule. All 225 mixed service desk requests succeeded at 17 ms p95. PostgreSQL restart readiness took 4.98 seconds. The verified logical restore took 2.89 seconds. The signed integration paused execution, resumed approved work on two web replicas, blocked a changed queue, withdrawn article, expired grant and cancelled grant, and verified a single guidance effect with two independent requester confirmations. The restore retained the completed and blocked run histories and permissions. This local workload measures existing service desk routes. [Recovery increment HTTP observations](load-major-recovery.json) · [Recovery increment timings](recovery-major-recovery.json)

## Enterprise analytics and SLA increment

The 17 December 2026 signed local PostgreSQL integration exercised 12,729 incident records, including 12,720 deliberately generated historical, holdout and open cases. The analytics runner scheduled 150 requests over fifteen seconds, alternating tenant-wide and service-filtered dashboards and predictive insights. All requests succeeded. The overall median was 69 ms, p95 193 ms and p99 233 ms. The ninety-day enterprise dashboard route had 233 ms p95; the ninety-day predictive query had 106 ms p95. The chosen local verification target was 500 ms p95. [Raw analytics observations](load-analytics.json)

The labelled chronological holdout evaluated 601 cases for a Brier score of 0.0002. The fixture intentionally gives VPN and payroll contrasting recovery-duration patterns, verifying the calculation and evidence boundary. Forecast quality for real incidents requires representative pilot data. The run also preserved published policy assignments, legacy backfill and restored analytics counts. [Synthetic predictive evaluation](predictive-evaluation.json)

The existing mixed service desk workload completed all 225 requests at 19 ms p95. PostgreSQL restart readiness returned in 4.73 seconds and logical restore verification completed in 3.11 seconds. [Service desk observations](load-sla-increment.json) · [Recovery timings](recovery-sla-increment.json)

## Business-calendar and managed integration increment

The 17 December 2026 initial completed signed integration rehearsal used the Windows Debug .NET 10 host with Sinew 1.0.0 and isolated PostgreSQL 17.6/RabbitMQ 4.1.8 containers, with a separate loopback HTTP provider ledger. The integration workload scheduled 150 scoped reads at ten requests per second across the calendar, policy, monitoring and remediation resources. All succeeded, with median 7 ms, p95 14 ms and p99 25 ms. Per-route p95 was 10 ms for calendar history, 17 ms for SLA policies, 15 ms for monitoring receipts and 14 ms for remediation summaries. The scope contains a small synthetic monitoring/remediation dataset; these observations concern a local read workload. [Raw observations](load-integrations.json)

The signed workflow reconciled a dropped provider reply using one reserved dispatch and one provider effect, waited for independent health evidence, and persisted verified incident recovery. Two web executors competed for leased work. Changed evidence after approval and an unlisted target prevented fresh execution. The signed analytics workload covered 12,732 incident records, completed 150/150 at 94 ms p95 and evaluated 601 synthetic holdout cases with Brier score 0.0002. Calendar-bound and monitoring-origin predictions abstain pending cohort calibration. The desk workload completed 225/225 at 16 ms p95. [Analytics observations](load-analytics-integrations.json) · [Synthetic holdout](predictive-evaluation-integrations.json) · [Desk observations](load-desk-integrations.json)

Restart readiness took 5.31 seconds and isolated logical dump/restore plus application verification took 3.44 seconds. The restore retained the verified operation, receipt, incident state and versioned SLA deadline. The pilot still requires live Entra sign-in, provider qualification, managed database failover and point-in-time restore. [Recovery timings](recovery-integrations.json)


### Final Release verification

The subsequent Windows Release host included the durable dispatch seal. The signed test deliberately made a previously observed provider receipt disappear. ServiceMind retained its original operation and single reserved dispatch, entered needs-attention, accepted an independently authorised status-only reconciliation, and verified recovery after the receipt and health evidence returned. The restored database retained the seal, operation, receipt, verified incident and calendar binding.

The final integration read workload completed 150/150 requests at ten per second, with 8 ms median, 22 ms p95 and 37 ms p99. Per-route p95 was 20 ms for calendars, 29 ms for policies, 21 ms for monitoring receipts and 23 ms for remediation summaries. Analytics completed 150/150 at 248 ms p95 on 12,732 incident records, with 601 synthetic holdout cases and Brier score 0.0002. Desk load completed 225/225 at 19 ms p95. Database restart readiness took 4.78 seconds; logical dump, restore and verification took 3.40 seconds. These local runs qualify the stated synthetic workload under the observed conditions.

[Integration reads](load-integrations-release.json) · [Analytics reads](load-analytics-integrations-release.json) · [Synthetic holdout](predictive-evaluation-integrations-release.json) · [Desk workload](load-desk-integrations-release.json) · [Recovery timings](recovery-integrations-release.json)

The final Linux Release image build (local manifest sha256:34f69aa15b928708d81ca591b8dd9b5fc9cc54ce351b070e51f40afa8bbd6331) passed all 17 Playwright journeys in 59.0 seconds using a disposable container. The three final native Release calendar and remediation scenarios also passed. Both existing native preview databases migrated successfully.

## Enterprise inventory, discovery and paging increment

The 17 December 2026 UTC signed Windows Release rehearsal used .NET 10, Sinew 1.0.0, PostgreSQL 17.6 and RabbitMQ 4.1.8 in isolated containers, and a local HTTP fixture implementing the PagerDuty Events v2 contract. The bounded inventory contained 485 configuration items and 482 relationships. An impact traversal returned 480 downstream items. The collector submitted 400 observations in eight signed 50-item batches. Individual batch times ranged from 76 to 196 ms, and collection plus graph and pagination checks took 1,050 ms. [Ingestion and graph measurements](inventory-ingestion.json)

The read driver scheduled ten requests per second over fifteen seconds. Across 150 inventory reads and 150 paging reads, every request succeeded. Overall inventory p50/p95/p99 was 6/13/22 ms, and paging was 4/7/14 ms. The enterprise graph route had p95 14 ms and the 480-item impact route had p95 20 ms. [Inventory raw observations](load-inventory.json) · [Paging raw observations](load-paging.json)

Forty committed P1 alerts resumed after starting two web executors. With a 100 ms synthetic provider delay, the cohort reached 40 distinct accepted keys with one provider attempt each and a peak of two concurrent HTTP requests. Drain and host startup took 3.53 seconds. A separate known rate-limit rejection retried safely, a lost provider response stayed uncertain after restart, and an alert acknowledged while execution was paused produced no provider trigger. [Paging drain evidence](paging-drain.json)

Integration workload 150/150 at 7 ms p95, analytics 150/150 at 109 ms p95 on 12,775 incident records, and desk workload 225/225 at 14 ms p95 also passed. Database restart readiness took 4.77 seconds. The logical dump, restore and application verification took 3.85 seconds. Restored records verified the reviewed observations, cross-service graph edges, accepted paging sequence and original uncertain paging intent. The restored host had outbound paging disabled. [Integration regression](load-integrations-inventory-paging.json) · [Analytics regression](load-analytics-inventory-paging.json) · [Desk regression](load-desk-inventory-paging.json) · [Recovery](recovery-inventory-paging.json)

These local synthetic observations exercise the stated application and provider contract. Actual PagerDuty notification delivery, Azure resource collection, operator identity mapping and managed cloud failover still require pilot qualification.

Final Linux Release image (local manifest sha256:63a724650e5cc8a08a75de4811dd20df9bee587ecac01fe37484d8155beeef3b) passed all 20 Playwright journeys using a disposable container. The two native local preview databases migrated successfully and served the updated React bundle. The revised Azure application template compiled; Bicep reported the existing warnings about unavailable metadata for the pinned Microsoft.App resource types.

## Governed AI automation and enterprise qualification increment

The 18 December 2026 signed Windows Release rehearsal used .NET 10, Sinew 1.0.0, disposable PostgreSQL 17.6 and RabbitMQ 4.1.8, and a loopback provider fixture. The reproducibly trained Naive Bayes model had 30 labelled training cases, 18 separate evaluation cases and four additional safety cases per service.

| Held-out metric | VPN rules | VPN learned | Payroll rules | Payroll learned |
| --- | ---: | ---: | ---: | ---: |
| Correct | 16/18 | 18/18 | 16/18 | 18/18 |
| Recommendation precision | 91.7% | 100% | 100% | 100% |
| Recommendation coverage | 66.7% | 66.7% | 55.6% | 66.7% |
| Additional policy abstentions | 4/4 | 4/4 | 4/4 | 4/4 |

Both evaluations passed their predeclared gates, taking 35.24 and 8.04 ms respectively, including the persistence boundary. The corpus and model hashes, case-level predictions and abstentions are retained. These intentionally compact labelled synthetic results require representative pilot data for calibration and operational generalization. [VPN evaluation](model-evaluation-vpn.json) · [Payroll evaluation](model-evaluation-payroll.json)

The independent reviewer promoted the evaluated digest for both services. Signed operator and manager tests denied self-promotion, cross-queue access, advanced action without a proposal, mismatched signal replay, reuse by another operator, and unlisted targets. Source withdrawal after approval blocked dispatch before any provider attempt. Revocation invalidated an existing proposal and returned subsequent advice to the rules baseline. One independently approved fixed VPN cache refresh and one Payroll status-cache refresh each produced a matching provider health receipt and verified incident. Qualification showed evidence in all six checks for both services, including a complete Payroll paging lifecycle. Outstanding fixture discovery or ambiguous paging remained visible. [VPN qualification](qualification-vpn.json) · [Payroll qualification](qualification-payroll.json)

| Local workload | Succeeded | Scheduled rate | p95 |
| --- | ---: | ---: | ---: |
| Automation catalogue and qualification reads | 150/150 | 10/s | 28 ms |
| Persisted Payroll proposals | 30/30 | 5/s | 46 ms |
| Inventory reads | 150/150 | 10/s | 20 ms |
| Paging reads | 150/150 | 10/s | 15 ms |
| Integration reads | 150/150 | 10/s | 16 ms |
| Analytics reads | 150/150 | 10/s | 116 ms |
| Mixed service desk requests | 225/225 | 15/s | 21 ms |

Automation read p50/p99 was 9/35 ms and proposal write p50/p99 was 22/67 ms. The read corpus included 488 CIs and 482 dependency edges; every proposal write used a distinct previously triaged Payroll incident and validated the expected learned recipe. Proposal writes create recommendations. Provider execution and health verification are measured separately. [Automation reads](automation-load.json) · [Proposal writes](automation-proposals-load.json) · [Inventory](load-inventory-automation.json) · [Paging](load-paging-automation.json) · [Integrations](load-integrations-automation.json) · [Analytics](load-analytics-automation.json) · [Desk](load-desk-automation.json)

Forty paging effects drained with two concurrent provider requests in 4.24 seconds at the configured 100 ms fixture delay. Analytics covered 12,810 incident records with 601 synthetic holdout outcomes and a Brier score of 0.0002. PostgreSQL restart readiness took 4.77 seconds. Logical dump, restore and signed application verification took 3.72 seconds. The restored records included the two advanced provider recoveries, linked proposals, independent model deployments and evaluation results. [Ingestion](automation-inventory-ingestion.json) · [Paging drain](automation-paging-drain.json) · [Predictive evaluation](predictive-evaluation-automation.json) · [Recovery](recovery-automation.json)

The native Release workspace passed all 22 Playwright journeys. The final Linux Release image (local manifest sha256:8a7b6429104b92ec4f8e3e529b85a26f09f245d3c1fbec783caf65c0edacf55b) passed the same 22 journeys in a disposable container. Both existing native preview databases upgraded and served the new workspace bundle. The updated Azure application template compiled with the existing BCP081 warnings on pinned Microsoft.App resource types. Live external provider effects, production model calibration, cloud failover and point-in-time restore require the dedicated pilot.

## Live pilot qualification preparation

On 18 December 2026 UTC, Azure's identity authority rejected the cached Free Trial tenant with AADSTS90002. The authenticated group preflight failed and retained a blocked result with no pilot origin. No live Azure subscription was provisioned, and actual PagerDuty and managed remediation providers were unavailable for testing. [Blocked preflight record](azure-pilot-preflight-blocked.json)

The signed local Release rehearsal verified the deployment-scoped qualification ledger with distinct manager and reviewer identities. It rejected malformed evidence, wrong-tenant and single-queue access, self-review, unauthorized submission and stale reviews. An independently accepted blocked outcome remained blocked. A new passing version received its own review. The integration profile remained a rehearsal. [Recorded qualification review](pilot-evidence-review.json)

The synthetic capacity corpus included 202 persisted qualification observations across the eleven gates. The driver made 150 scoped qualification reads at ten per second. All succeeded with median 12 ms, p95 30 ms and p99 47 ms. Regression reads completed 150/150 each for inventory (25 ms p95), paging (15 ms p95), automation (27 ms p95), integrations (15 ms p95) and analytics (121 ms p95 on 12,810 incidents). All 30 advanced proposal writes succeeded at 47 ms p95; the mixed service desk workload completed 225/225 at 20 ms p95. [Qualification reads](load-pilot-qualification.json) · [Automation reads](load-automation-pilot-qualification.json) · [Proposal writes](load-proposals-pilot-qualification.json) · [Inventory](load-inventory-pilot-qualification.json) · [Paging](load-paging-pilot-qualification.json) · [Integrations](load-integrations-pilot-qualification.json) · [Analytics](load-analytics-pilot-qualification.json) · [Desk](load-desk-pilot-qualification.json)

Local PostgreSQL restart readiness recovered in 4.84 seconds. Logical dump/restore with signed application verification completed in 4.06 seconds and retained the pilot evidence review history and associated module records. [Recovery observations](recovery-pilot-qualification.json)

The native Release React workspace passed 23 Playwright journeys. The final Linux Release image (local manifest sha256:8e284585e5977f4d4131629101b529f1bbb00f8f0380ef3db9fa0a5f8500f91d) passed all 23 journeys in a disposable container. Both existing local preview databases migrated and served the new qualification workspace. Both foundation and pilot Bicep templates compiled with existing BCP081 type metadata warnings. Qualify live Entra sign-in, actual provider receipts and effects, deployed workload scale, managed standby and point-in-time recovery when the authorized dedicated pilot becomes available.
