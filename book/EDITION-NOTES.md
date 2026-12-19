# Companion exercises and design decisions

Start with the [eligibility lab](../guide/01-onboarding-eligibility.md) to run ServiceMind locally. Application and mechanism examples use C#/.NET 10; setup, HTTP checks and operational commands use PowerShell 7. SQL, Bicep and YAML describe their respective database and deployment concerns. Package versions, licences and specification status are given as of December 2026.

## What you can try

The full onboarding demo lets you switch between Maya, Priya, Daniel and Oliver, the operator. Run it before the individual lessons if you want to see how a saved approval, independently delivered work, and training evidence fit together. [Run the ServiceMind demo](../guide/02-servicemind-demo.md)

The remaining labs use the service desk sample, a separate solution in `samples/ServiceMind.ServiceDesk` that extends ServiceMind from Maya's onboarding into IT service management. Build it on its own, following its README. Each lab applies reasoning from the chapters it lists to a different workflow. [Companion labs and pilot evidence](COMPANION-LABS.md) collects the related notes chapter by chapter.

After Chapter 15, try the headset request in the sample. Reproduce a stale review, then trace the decision, manual dispatch task and requester’s receipt. [Run the headset request lab](../samples/ServiceMind.ServiceDesk/guide/03-headset-request.md)

After Chapter 22, find a VPN or payroll article and trace it into a draft. Withdraw the revision and recheck both the citation and the draft. [Run the knowledge and copilot lab](../samples/ServiceMind.ServiceDesk/guide/05-knowledge-copilot.md)

After Chapter 29, hand off a VPN incident without resetting its deadline, acknowledge a critical alert and compare a payroll status lookup with a confirmed repair. [Run the service desk lab](../samples/ServiceMind.ServiceDesk/guide/04-service-desk.md)

After Chapters 21 and 30, test which queue can act after a handoff and verify records in a restored PostgreSQL database. [Run the permissions and recovery lab](../samples/ServiceMind.ServiceDesk/guide/06-queue-permissions-and-recovery.md)

The [React workspace](../samples/ServiceMind.ServiceDesk/guide/07-workspace.md) shows these workflows in a shared employee and analyst application. Each companion lab also retains its original lightweight browser page.

After Chapters 18, 21 and 30, extend the incident history into a problem, trace the dependency impact of a proposed change, and observe why the reviewer must reassess after configuration changes. The [problem, change and CMDB lab](../samples/ServiceMind.ServiceDesk/guide/08-problem-change-cmdb.md) uses the React analyst workspace and the production-profile SQL schema.

After Chapters 15, 22 and 30, run the [major incident and recovery lab](../samples/ServiceMind.ServiceDesk/guide/09-major-incident-recovery.md). Inspect diagnostic citations, a separated public status message, an independently approved recovery run, and the committed workflow state after restart and requester verification.

After Chapters 16, 21, 33 and 34, use the [analytics and SLA lab](../samples/ServiceMind.ServiceDesk/guide/10-analytics-sla.md) to compare role-scoped aggregate projections, captured deadlines, a time-split survival estimate and measured PostgreSQL analytics under a labelled synthetic workload.

After Chapters 10, 15, 21, 27, 29, 30 and 33, run the [business-calendar and managed remediation lab](../samples/ServiceMind.ServiceDesk/guide/11-business-calendar-integrations-remediation.md). Inspect regional working hours, immutable SLA binding, signed application-role ingestion, independent approval and separately verified provider health. Live provider integration and Azure qualification are separate release gates, outside this edition.

After Chapters 10, 13, 21, 27, 29, 30, 33 and 34, run the [enterprise inventory, discovery and paging lab](../samples/ServiceMind.ServiceDesk/guide/12-inventory-discovery-paging.md). Inspect cross-queue dependency impact, source-scoped observations, reviewed configuration updates and durable external paging. The local provider fixture verifies ambiguous replies and rate limits.

After Chapters 16, 21, 22, 29, 30, 33 and 34, run the [governed AI automation lab](../samples/ServiceMind.ServiceDesk/guide/13-governed-ai-automation-and-qualification.md). Compare the fixed rules baseline with a reproducibly trained classifier, inspect independent deployment and remediation decisions, and follow the proposal through verified recovery. Production model calibration and actual provider qualification are separate release gates, outside this edition.

After Chapters 21 and 27–34, run the [live pilot qualification lab](../samples/ServiceMind.ServiceDesk/guide/14-live-pilot-qualification.md). Compare planned release gates with actual deployment receipts and independent evidence decisions. Live cloud and provider evidence is outside this edition.

| Area | Exercise | What it covers |
| --- | --- | --- |
| .NET and Sinew | Advisory eligibility over HTTP, including synthetic caller denials | .NET 10, Sinew 1.0.0 and the documented Windows x64 publishing toolchain |
| Requests | HTTP intake, confirmed terms, stale review, approval and cancellation across restart | .NET 10, Sinew 1.0.0, Microsoft.Data.Sqlite 10.0.16 for the labs and Npgsql 10.0.4 for the PostgreSQL profile |
| Decisions and delivery | C# policy, transaction faults and duplicate handling | JIT console lessons with a disposable SQLite database |
| AI and onboarding | Candidate validation, permitted retrieval and task accounting | Synthetic fixtures and a separate optional local runner setup |
| Digital trust | Issuer, holder, verifier, disclosure digest and local acceptance | SdJwt.Net 1.0.10 in the JIT protocol lesson; RFC 9901 with key binding required by ServiceMind |
| Cloud and performance | Local dependency recipe, Bicep messaging foundation, HTTP parity and recorded startup | The durable workflow runs locally over PostgreSQL and RabbitMQ; the Azure templates compile but were not deployed for this edition |

Use the [companion source](https://github.com/thomas-tran/modern-dotnet-architecture) for the application, lesson project, PowerShell scripts and recorded measurements. The console lessons establish specific properties. The onboarding demo's production profile runs the whole PostgreSQL, RabbitMQ and provider workflow, and `scripts/Test-ServiceMindProduction.ps1` verifies it.

## Find the right exercise

Run the console lessons from the companion repository root using `dotnet run -c Release --project src/ServiceMind.Lessons -- <command>`. Chapters 4 and 5 run two lessons early; `dotnet run` builds the project on first use. Chapter 9 checks the SDK, builds the project and explains the shared helpers. The project supplies each full class. Chapters 12, 17 and 20 print selected passages beside the decisions they explain. Run the project command to exercise the whole lesson.

| Ch. | Lesson command or source | Tools or input |
| --- | --- | --- |
| 1 | ClaimSources.cs and DesignReview.cs | File-based .NET 10 lessons saved in one directory |
| 3 | ArchitectureChoice.cs | File-based .NET 10 lesson |
| 4, 9 | race; race-without-revision-guard | .NET 10; temporary SQLite file |
| 5, 8 | Requests host, `src/Hosts/ServiceMind.Requests.Api` | .NET 10 and PowerShell 7 with a disposable SQLite database |
| 5, 17 | candidate <path-to-candidate.json> | Authored fixture or saved local-model result |
| 6 | ApprovalLesson.cs | File-based .NET 10 lesson |
| 7 | ModuleBoundary.cs | File-based .NET 10 lesson |
| 10 | contracts; MessageKinds.cs | .NET 10 |
| 12–13 | producer <new-file>, then consumer <same-file> | One saved SQLite file; run in order |
| 16 | IntakeTask.cs | File-based .NET 10 lesson |
| 18 | retrieval | Independent .NET fixture lesson |
| 19 | ToolAdapters.cs | File-based .NET 10 lesson; the first run restores its packages |
| 20 | plan | Independent .NET fixture lesson |
| 21 | ActorBoundary.cs | File-based .NET 10 lesson |
| 22 | DelegatedRead.cs | File-based .NET 10 lesson |
| 23 | disclosure | .NET 10; synthetic digest calculation |
| 23 | CredentialLesson.cs and NuGet.Config | Separate .NET 10 directory and pinned SdJwt.Net package |
| 23–24 | challenge | SQLite acceptance model after protocol verification |
| 27 | AzureMapping.cs | File-based .NET 10 lesson |
| 29 | producer <new-file>, then consumer <same-file> | A new temporary SQLite file that three consumers read |
| 30 | ReleaseGate.cs | File-based .NET 10 lesson |
| 33 | backlog; backlog 40 40 60 | Constant-rate calculation; the equal-capacity variant deliberately fails |
| 34 | ConsumerScaling.cs | File-based .NET 10 lesson |
| 35 | HistoricalBackfill.cs | File-based .NET 10 lesson |
| 36 | ExtractionDecision.cs | File-based .NET 10 lesson |
| 37 | PurchaseApproval.cs | File-based .NET 10 lesson |
| 38 | ContestedCancellation.cs | File-based .NET 10 lesson |

Standalone file-based C# lessons run outside another C# project. Chapter 23 creates `artifacts/reader-labs/credentials` and copies its package configuration there explicitly. The browser host, console project, publishing commands and PowerShell scripts use the companion repository root.

## Follow the sender into the receiver

The [Chapter 12 producer](chapters/12-reliable-messaging-with-the-transactional-outbox.md) and [Chapter 13 consumer](chapters/13-idempotency-inboxes-and-duplicate-delivery.md) share `artifacts/reader-labs/lab.db`. Run the two commands in order with the same new filename. The receiver processes the exact M9 and E9 payloads committed by the sender.

To repeat, choose another fresh filename. The producer refuses to overwrite its previous result, and the receiver creates its tables once. Their C# classes share the connection and transaction helpers in LessonSupport.cs.

## Verify the companion

From PowerShell 7 in the repository root:

```powershell
& ./scripts/Test-Companion.ps1
```

The script checks printed C# against companion source, builds and exercises every mechanism lesson, runs the deliberate failure variants, runs every standalone C# listing (Chapters 1, 3, 6, 7, 10, 16, 19, 21–23, 27, 30 and 34–38) and passes Chapter 17's saved fixture through its validator. With the two Windows executables from Chapter 32, add HTTP parity:

```powershell
& ./scripts/Test-Companion.ps1 -Binary artifacts/jit/ServiceMind.Eligibility.exe,artifacts/aot/ServiceMind.Eligibility.exe
```

Chapter 33 uses `benchmarks/Measure-Startup.ps1` for a separate performance experiment. Passing the functional checks does not establish a performance result.

## Verify selected evidence and messaging configuration

[Chapter 23](chapters/23-accepting-verifiable-evidence-from-outside-your-boundary.md) issues synthetic credentials, withholds the score and rejects wrong challenge, wrong audience and changed disclosure. The separate C# SQLite lesson models one-time local acceptance after verification. It does not authenticate the account or connect the protocol to the application host.

The [Azure messaging files](../infra/azure/README.md) match Chapter 28's Bicep and manual preview example. Compilation checks the template. A complete deployment also needs the application hosts, data adapters and tests of allowed and denied identities.

## Architecture decision index

An architecture decision record captures the context, alternatives, choice and conditions that would justify revisiting it. The [reference architecture](REFERENCE-ARCHITECTURE.md) holds the decision records, ADR-01 to ADR-11. Use this index to reach the discussion around each choice.

| Decision | Read the rationale |
| --- | --- |
| ADR-01 · Deployment | [Chapter 3](chapters/03-choosing-an-architecture-for-a-greenfield-dotnet-application.md) and [Chapter 7](chapters/07-designing-a-modular-monolith.md), revisited in [Chapter 35](chapters/35-evolving-the-modular-monolith.md) and [Chapter 36](chapters/36-when-to-introduce-microservices.md) |
| ADR-02 · Source structure | [Chapter 5](chapters/05-understanding-vertical-slice-architecture.md), [Chapter 6](chapters/06-combining-vertical-slices-with-clean-architecture.md) and [Chapter 9](chapters/09-modelling-business-rules-approvals-and-concurrency.md) |
| ADR-03 · Delivery | [Chapter 12](chapters/12-reliable-messaging-with-the-transactional-outbox.md) and [Chapter 13](chapters/13-idempotency-inboxes-and-duplicate-delivery.md) |
| ADR-04 · AI authority | [Chapter 16](chapters/16-where-artificial-intelligence-belongs-in-an-application.md), [Chapter 17](chapters/17-obtaining-and-validating-structured-model-output.md), [Chapter 19](chapters/19-exposing-application-capabilities-as-tools.md) and [Chapter 22](chapters/22-governing-agent-identity-capabilities-and-human-approval.md) |
| ADR-05 · External evidence | [Chapter 21](chapters/21-designing-identity-and-authorisation-boundaries.md), [Chapter 23](chapters/23-accepting-verifiable-evidence-from-outside-your-boundary.md) and [Chapter 24](chapters/24-integrating-verifiable-evidence-into-business-workflows.md) |
| ADR-06 · Runtime | [Chapter 32](chapters/32-source-generation-sinew-and-native-aot.md) and [Chapter 33](chapters/33-measuring-application-and-workflow-performance.md) |
| ADR-07 · Data access | [Chapter 9](chapters/09-modelling-business-rules-approvals-and-concurrency.md), [Chapter 12](chapters/12-reliable-messaging-with-the-transactional-outbox.md) and [Chapter 26](chapters/26-testing-the-architecture.md) |
| ADR-08 · Local orchestration | [Chapter 25](chapters/25-building-a-reproducible-local-development-environment.md); the Aspire alternative is also discussed in [Chapter 3](chapters/03-choosing-an-architecture-for-a-greenfield-dotnet-application.md) and [Chapter 26](chapters/26-testing-the-architecture.md) |
| ADR-09 · Observability | [Chapter 29](chapters/29-observability-diagnostics-and-operational-recovery.md) |
| ADR-10 · Agent tools | [Chapter 19](chapters/19-exposing-application-capabilities-as-tools.md) and [Chapter 22](chapters/22-governing-agent-identity-capabilities-and-human-approval.md) |
| ADR-11 · Boundary enforcement | [Chapter 7](chapters/07-designing-a-modular-monolith.md) and [Chapter 26](chapters/26-testing-the-architecture.md) |
| Azure hosting | [Chapter 27](chapters/27-mapping-the-reference-architecture-to-azure.md) |

## Corrections

When reporting an error, identify the edition, chapter, figure or listing, and the observed behaviour. Include tool and package versions for an executable example. Use synthetic data when showing a failure. [Companion repository](https://github.com/thomas-tran/modern-dotnet-architecture)
