# ServiceMind implementation plan

The [application design](APPLICATION-DESIGN.md) defines the target. Build and verify the demonstration in this repository, with one runnable journey from submission to outcome. Keep the standalone book separate from development status.

| Increment | Deliverable | Acceptance evidence | Book |
| --- | --- | --- | --- |
| 1. Runnable local demo | Browser UI, .NET 10 host, Sinew commands and queries, versioned plan, seeded actors, SQLite data and worker | Maya submits seven days, edits to three, stale approval conflicts, exact retry returns original decision, independent deliveries and task states survive restart | 4, 6, 9–16 |
| 2. Provider and cancellation | Separate durable provider simulator, stable operation and release identities, operator controls | Pause dispatch and retain approval, lose the provider reply, recover original reference, cancel and release only attributable resources | 15–17, 31, 40 |
| 3. AI and training | Candidate extraction and clarification, optional local inference, scoped status tool, training assignment and completion | Missing duration prompts clarification. Agent can read a granted plan and cannot approve. Revocation takes effect on another read. | 18–23 |
| 4. Contractor evidence | Synthetic issuer and holder, real SdJwt.Net verification, one-use acceptance | Daniel shows completion while withholding score. Replay fails. Evidence unlocks only matching tasks. Recheck before provider start and result acceptance. | 24–27 |
| 5. Repeatable demonstration | PowerShell acceptance runner, Docker build and durable data volumes, operator guidance | Same synthetic history runs through the HTTP interface, including process restart and working browser flow. No Azure resources required. | 28, 31 |
| 6. Production-profile messaging | PostgreSQL migrations, Sinew outbox, relay and inbox with RabbitMQ, real broker restart and independent subscriptions | Repeat local fault matrix across actual processes and prove transaction participation with PostgreSQL. Add quarantine and authorised replay. | 12–17, 28, 31 |
| 7. Advanced Sinew and scale | Retained reminders and expiry, cancellable progress, route manifest review, bounded saga and cohort exercise | Demonstrate persisted schedules, repeated delivery, revoked access, uncertain provider effects and exact cohort outcome accounting. Qualify ordering, batching and partitioning separately. | 17, 22–23, 34–36 |
| 8. Azure qualification | Container Apps, PostgreSQL, Service Bus, scoped identities, Bicep and protected deployment | Prove allowed and denied access with actual identities, compatible rollout, one provider recovery incident, restore and teardown. | 29–32 |
| 9. Evolution and publication | Equivalent JIT/AOT comparisons, projection migration and execution-owner cutover, matched companion and book | Reconcile outstanding work through cutover. Rebuild editions and have an independent reader complete a clean local walkthrough. | 33–40 |

## Implementation order for the local demo

1. Extend the solution with a dedicated demonstration host. Retain the small teaching hosts and their contracts. Build the end-to-end workflow in vertical slices by introducing one operation at a time.
2. Add an application database and an independently persistent provider simulator. Commit the approval receipt, decision and outgoing work in one transaction. Give the operator explicit controls for pausing delivery and losing a provider reply.
3. Surface the same API in a browser view. Show actor, displayed revision, pending work, outcome and activity. Keep reviewer approval as a separate action.
4. Add deterministic intake and the optional local runner, delegated status and synthetic training evidence. Exercise schema validation, challenge consumption and account binding before accepting a receipt.
5. Verify through the public entry points and Docker where available. Record each proved condition with its actual environment and keep Azure deployment as its own gate.

## Demonstration evidence

Increments 1–5 form the local demo. The Windows HTTP suite and the Linux container suite exercised both synthetic employees, a stale approval, a successful approval retry, an unavailable relay, independent Timeline and notification delivery, a lost provider reply, cancellation during uncertainty, training evidence, grant revocation against an open stream, database expiry and restart recovery. The browser proof reached all five task outcomes through the visible controls.

A cached Qwen3 1.7B model served by Ollama 0.12.11 produced a verified three-day candidate through the optional adapter. This is an integration smoke result. The held-out model evaluation and model selection remain separate work.

Use the [demo walkthrough](../../guide/02-servicemind-demo.md) and [acceptance script](../../scripts/Test-ServiceMindDemo.ps1) to reproduce the exercised scope.

## Version and qualification decisions

Start from the pinned .NET 10, Microsoft.Data.Sqlite and Sinew versions already in the repository. Use SdJwt.Net 1.0.10 from Chapter 26 for the credential demonstration. The SQL demo implements the application’s durable transitions in a single process. Wire the Sinew PostgreSQL and RabbitMQ packages into the production-profile increment after verifying store and transport compatibility with the selected Sinew tag.

The baseline can be replayed with deterministic actors, fixed task definitions and simulated provider effects. Real provisioning, a comparative model evaluation, broker deployment and Azure rollout have their own acceptance gates. Record budgets and service objectives from observed quantities when a production-oriented environment is selected. [Roadmap](../../ROADMAP.md)
