# Measure service performance and predict recovery risk

The React workspace provides three dashboards and a versioned service-level agreement (SLA) policy register. The .NET 10 application uses Sinew 1.0.0 for its query and command boundary, SQLite for the local companion and PostgreSQL for the production profile.

## 1. Explore a populated local dashboard

Build the frontend and Release application as described in the [workspace lab](07-workspace.md). Create a new synthetic analytics data directory from the repository root:

```powershell
& ./scripts/New-ServiceMindAnalyticsFixture.ps1 `
    -Binary ./src/ServiceMind.Demo/bin/Release/net10.0/ServiceMind.Demo.exe `
    -DataPath artifacts/analytics-lab-new
& ./src/ServiceMind.Demo/bin/Release/net10.0/ServiceMind.Demo.exe `
    --urls http://127.0.0.1:5083 --Demo:Data artifacts/analytics-lab-new
```

Open [the analytics companion](http://127.0.0.1:5083/) and select the Enterprise analytics viewer. Use a fresh directory for each run. The fixture initializes the real local application schema and creates 1,344 synthetic incidents, including 1,200 older training cases, 120 matured holdout cases and 24 recent open cases. It supplies deliberately different VPN and payroll recovery patterns and censored unresolved histories.

## 2. Inspect dashboard permissions

| Caller | Scope | Evidence |
| --- | --- | --- |
| Enterprise analytics viewer | Tenant-wide aggregate incident, problem, change, configuration, equipment, onboarding, major incident and workflow measures | Service and queue group counts, cohort trends, latency percentiles and aggregate predictive risk |
| Specialist or Service Desk analyst | Incidents currently assigned to the caller's queue, with specialist-owned module counts where permitted | Queue metrics and a bounded incident risk watchlist |
| Employee or contractor | Own incidents | Personal response and resolution targets and aggregate service levels |
| SLA manager | Matching specialist queue and SLA policy-management role | Current policy, published revisions and publication controls |

1. Compare the enterprise dashboard with the Network Support queue dashboard. Switch to Payroll Support and check that the visible records and predictive groups reflect the new queue.
2. As Maya, open **My service levels** and then an incident. Inspect its original response and resolution due times. Enterprise aggregates and predictive risk are restricted to the appropriate roles.
3. Compare **Response SLA met** and **Resolution SLA met**. The denominator is completed targets plus targets already breached. A pending target within its deadline is excluded. Resolution requires a requester's confirmed recovery. The original incident-opening cohort determines trend and timing measures.
4. Select a seven, thirty or ninety-day period. Module counts reflect the current states of records opened in the interval. Configuration inventory is a current snapshot, and onboarding measures records updated during the interval.

## 3. Publish a versioned SLA policy

1. As Network SLA manager, open **SLA policies**. The baseline elapsed-time response targets are 15 minutes for P1, four hours for P2 and 24 hours for P3. The corresponding baseline resolution targets are four, 24 and 72 hours.
2. Publish a new P1 response target and resolution target with a rationale. `ServiceMind.SlaManager` and the matching specialist queue role are both required. Publication checks the expected policy version and retains the publisher and rationale for audit.
3. Report another organisation-wide VPN incident as Maya. Inspect its captured policy version and deadlines. The report and SLA assignment commit in one SQL transaction.
4. Compare a historical incident and escalate or hand off an existing case. Its original priority, response deadline and resolution deadline remain the captured service-level contract. The upgrade uses the saved response due time for existing records and derives the baseline resolution target from their original impact. The additive migration persists that assignment.

The initial policy uses elapsed UTC time. Business calendars, pauses, different contractual time zones and escalation-specific additional targets require their own future qualification.

## 4. Interpret predictive insights

The Kaplan–Meier estimator models the historical probability that recovery takes longer than a given duration. ServiceMind groups observations by service and originally assigned priority within the authorized scope. Requester-confirmed recovery is an observed event. A case still open at the training cutoff is right-censored at that time. The product-limit estimate multiplies the proportion remaining after each observed recovery event. [Survival estimator formula](https://support.sas.com/documentation/cdl/en/statug/66859/HTML/default/statug_lifetest_details02.htm)

The training window covers ninety days ending seven days before the snapshot. Each group uses at most 2,000 of the most recent eligible records. For a recent active incident of age `a` and original resolution budget `d`, the conditional estimate is `S(d) / S(a)`, where `S` is the fitted recovery survival function. The estimate is available only while a deadline is still in the future, with at least twenty comparable cases remaining at risk and five observed recoveries. The model abstains if historical follow-up does not support the deadline.

- High risk is an estimate of 65% or above. Moderate risk is an estimate of 35% to under 65%.
- Already overdue cases are observed breaches. They appear separately from predictions.
- The active-case assessment examines up to 1,000 cases ordered by deadline. The dashboard displays coverage, abstentions and the permitted queue's top watchlist.
- The time-split holdout scores up to 2,000 matured deadlines after the training cutoff. With at least twenty scored cases, the Brier score is the mean squared difference between predicted breach probability and observed breach. Training uses observations as of the cutoff, censoring outcomes that occurred later.

The model provides a reproducible statistical prediction with advisory evidence. It has no authority to escalate, resolve, alter SLA policy or approve changes. Use its output to investigate upcoming recovery risk, and verify real-world quality on held-out production-appropriate data and business outcomes before adopting operational thresholds.

## 5. Verify performance, safety and recovery

The [workspace test](07-workspace.md#verify-the-react-workflow) exercises original policy deadlines, versioned publication, tenant and queue isolation, abstention, employee scope and mobile layout. The signed PostgreSQL integration additionally seeds a labelled 12,720-record analytics fixture and verifies migration backfill, permissions, time-split predictions, retained data and backup restoration.

On 17 December 2026, all 14 workspace scenarios passed on the native host and the packaged Linux container. The signed test processed 12,729 incident records. Its analytics workload completed 150 of 150 requests at 10 requests per second, with 193 ms p95 against a 500 ms local acceptance target. The workload mixed enterprise dashboards and predictive insight queries. The holdout evaluated 601 matured cases with a Brier score of 0.0002 on the deliberately separable synthetic patterns. The smaller populated companion fixture evaluated 120 matured deadlines with a Brier score of 0.1916 and displayed 24 current risk estimates. The existing mixed service desk workload completed all 225 requests at 19 ms p95. PostgreSQL restart readiness returned in 4.73 seconds, and logical backup and application-level restore verification completed in 3.11 seconds.

These results describe the local synthetic workloads and the validated statistical calculation. Production analytics capacity, customer-specific calibration, fairness, seasonality, data drift, live cloud failover and Entra identity qualification remain pilot activities. [Raw analytics and recovery observations](../benchmarks/pilot-local/README.md)
