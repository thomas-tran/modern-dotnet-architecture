# ServiceMind roadmap

## Delivery milestones

| Milestone | Deliverable | Acceptance evidence |
| --- | --- | --- |
| 0.1a | Onboarding eligibility lab | Run the same decision through Sinew on .NET 10 and Native AOT. A forged approval in a ticket cannot grant access. Exercise limits, invalid input and manual review. |
| 0.1b | Request lifecycle | Submit, edit, approve and cancel a revision. Verify tenant isolation and prevent self-approval. |
| 0.2 | Durable delivery | Compose starts PostgreSQL, RabbitMQ and the web app. Interrupt delivery after approval. Recover one logical operation despite retries and late replies. |
| 0.3 | Local intelligence | Run a labelled evaluation set through a fixture, rules and a local model. Report latency, memory, extraction accuracy and abstentions. |
| 0.4 | Contractor evidence | A local issuer, holder and verifier prove training without disclosing exam scores. Test expiry, binding, replay and account mismatch. |
| 0.5 | Agent governance | Register a constrained assistant, review the route manifest, revoke access and demonstrate denials. Evaluate optional delegation separately. |
| 0.6 | Azure | Deploy and remove an isolated sandbox. Test managed identities, real Service Bus, PostgreSQL, tracing, backups and cost. |
| 1.0 | Reference edition | Reproduce each milestone from a clean checkout, verify diagrams, audit dependencies and publish results and remaining limits. |

## Book outline

Refer to the [annotated contents](book/CONTENTS.md) for the teaching goals, figures and exercises. The [chapter 8 draft](book/chapters/08-approval-revisions.md) defines the next request-lifecycle acceptance criteria.

| Part | Chapters |
| --- | --- |
| I · Foundations | 01 The claimed approval · 02 Local startup · 03 Business boundaries · 04 Modular monolith |
| II · Features | 05 Submit a request · 06 Tenant queries · 07 Approval policy · 08 Revision and access tests |
| III · Reliability | 09 Commands and facts · 10 Broker outage · 11 Duplicate deliveries · 12 Late provider replies |
| IV · Local AI | 13 Rules baseline · 14 Small model evaluation · 15 Permitted retrieval · 16 Bounded agent tools |
| V · Identity | 17 Directory or credential · 18 Selective disclosure · 19 Holder binding · 20 Expired evidence |
| VI · Azure | 21 Web and worker hosts · 22 Infrastructure as code · 23 Recovery drills · 24 Cost and boundaries |
| VII · Performance | 25 Generated dispatch · 26 Native AOT · 27 JIT comparison · 28 Bulk onboarding · 29 Consumer scaling · 30 AI cost · 31 Failure injection · 32 Capacity planning |

## Performance experiments

- Compare direct and dispatched calls with identical business work. Account for authorisation and allocation separately.
- Alternate 30 fresh starts of the same self-contained JIT and AOT eligibility app. Measure time to first successful request, published size and idle and peak RSS. Compare warm latency percentiles, errors and throughput at 1, 16 and 64 clients.
- Simulate 10, 100, 1,000 and 10,000 starters with five tasks each. Stop the broker for 60 seconds. Track pending age, completed cases, duplicate effects and time to drain.
- Evaluate live inference separately. Record exact model, hardware, OS, runtime, package lock, code revision, test data and raw results. A binary that starts successfully is evidence of compatibility only.

Azure is the first cloud target. Consider AWS and Google Cloud after validating a second provider against the same contracts. Milestone 0.1a has passed its Windows x64 compatibility check. The lab chapter records the result. Performance experiments and later milestones remain planned.
