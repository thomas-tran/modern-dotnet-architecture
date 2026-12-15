# Companion exercises and design decisions

Start with the [eligibility lab](../guide/01-onboarding-eligibility.md) to run ServiceMind locally. Application and mechanism examples use C#/.NET 10; setup, HTTP checks and operational commands use PowerShell 7. SQL, Bicep and YAML describe their respective database and deployment concerns.

## What you can try

The full onboarding demo lets you switch between Maya, Priya, Daniel and the operator. Run it before the individual lessons if you want to see how a saved approval, independently delivered work, and training evidence fit together. [Run the ServiceMind demo](../guide/02-servicemind-demo.md)

| Area | Exercise | What it covers |
| --- | --- | --- |
| .NET and Sinew | Advisory eligibility over HTTP, including synthetic caller denials | .NET 10, Sinew 1.0.0-rc.2 and the documented Windows x64 publishing toolchain |
| Requests | HTTP intake, confirmed terms, stale review, approval and cancellation across restart | .NET 10, Sinew 1.0.0-rc.2 and Microsoft.Data.Sqlite 10.0.16 |
| Decisions and delivery | C# policy, transaction faults and duplicate handling | JIT console lessons with a disposable SQLite database |
| AI and onboarding | Candidate validation, permitted retrieval and task accounting | Synthetic fixtures and a separate optional local runner setup |
| Digital trust | Issuer, holder, verifier, disclosure digest and local acceptance | SdJwt.Net 1.0.10 in the JIT protocol lesson; RFC 9901 with key binding required by ServiceMind |
| Cloud and performance | Local dependency recipe, Bicep messaging foundation, HTTP parity and recorded startup | Complete cloud and durable-workflow integrations remain design walkthroughs |

Use the [companion source](https://github.com/thomas-tran/modern-dotnet-architecture) for the application, lesson project, PowerShell scripts and recorded measurements. The console lessons establish specific properties; they do not implement the whole PostgreSQL, RabbitMQ and provider workflow.

## Find the right exercise

Run the console lessons from the companion repository root using `dotnet run -c Release --project src/ServiceMind.Lessons -- <command>`. Chapter 10 explains the shared helpers and initial build. The project supplies each full class. Chapters 14, 20 and 22 print selected passages beside the decisions they explain. Run the project command to exercise the whole lesson.

| Ch. | Lesson command or source | Tools or input |
| --- | --- | --- |
| 6 | Persistent Requests API | .NET 10 and PowerShell 7 with a disposable SQLite database |
| 7 | ApprovalLesson.cs | File-based .NET 10 lesson in a separate directory |
| 10 | race | .NET 10; temporary SQLite file |
| 12 | contracts | .NET 10 |
| 14–15 | producer <new-file>, then consumer <same-file> | One saved SQLite file; run in order |
| 19–20 | candidate <path-to-candidate.json> | Authored fixture or saved local-model result |
| 21–22 | retrieval; plan | Independent .NET fixture lessons |
| 23 | DelegatedRead.cs | File-based .NET 10 lesson |
| 25 | disclosure | .NET 10; synthetic digest calculation |
| 26 | CredentialLesson.cs and NuGet.Config | Separate .NET 10 directory and pinned SdJwt.Net package |
| 26 | challenge | SQLite acceptance model after protocol verification |
| 35 | backlog; backlog 40 40 60 | Constant-rate calculation; equal-capacity variant deliberately fails |

Standalone file-based C# lessons run outside another C# project. Chapter 26 creates a directory under artifacts and copies its package configuration explicitly. The browser host, console project, publishing commands and PowerShell scripts use the companion repository root.

## Follow the sender into the receiver

The [Chapter 14 producer](chapters/14-reliable-messaging-with-the-transactional-outbox.md) and [Chapter 15 consumer](chapters/15-idempotency-inboxes-and-duplicate-delivery.md) share `artifacts/reader-labs/lab.db`. Run the two commands in order with the same new filename. The receiver processes the exact M9 and E9 payloads committed by the sender.

To repeat, choose another fresh filename. The producer refuses to overwrite its previous result, and the receiver creates its tables once. Their C# classes share the connection and transaction helpers in LessonSupport.cs.

## Verify the companion

From PowerShell 7 in the repository root:

```powershell
& ./scripts/Test-Companion.ps1
```

The script checks printed C# against companion source, builds and exercises every mechanism lesson, runs the deliberate failure variants and compiles the standalone policy, delegated-read and credential listings. With the two Windows executables from Chapter 34, add HTTP parity:

```powershell
& ./scripts/Test-Companion.ps1 -Binary artifacts/jit/ServiceMind.Eligibility.exe,artifacts/aot/ServiceMind.Eligibility.exe
```

Chapter 35 uses `benchmarks/Measure-Startup.ps1` for a separate performance experiment. Passing the functional checks does not establish a performance result.

## Verify selected evidence and messaging configuration

[Chapter 26](chapters/26-verifying-contractor-credentials.md) issues synthetic credentials, withholds the score and rejects wrong challenge, wrong audience and changed disclosure. The separate C# SQLite lesson models one-time local acceptance after verification. It does not authenticate the account or connect the protocol to the application host.

The [Azure messaging files](../infra/azure/README.md) match Chapter 30's Bicep and manual preview example. Compilation checks the template. A complete deployment still needs the application hosts, data adapters and actual allowed and denied identity tests.

## Architecture decision index

An architecture decision record captures the context, alternatives, choice and conditions that would justify revisiting it. The [canonical architecture](REFERENCE-ARCHITECTURE.md) is the source for the decision records. Use this index to reach the discussion around each choice.

| Decision | Read the rationale |
| --- | --- |
| Organise a greenfield application around capabilities | [Chapter 4](chapters/04-choosing-an-architecture-for-a-greenfield-dotnet-application.md) and [Chapter 8](chapters/08-designing-a-modular-monolith.md) |
| Apply dependency inversion selectively | [Chapter 7](chapters/07-combining-vertical-slices-with-clean-architecture.md) |
| Preserve approval and outgoing duties together | [Chapter 14](chapters/14-reliable-messaging-with-the-transactional-outbox.md) |
| Constrain AI interpretation and tool authority | [Chapter 20](chapters/20-designing-structured-and-deterministic-ai-integrations.md) and [Chapter 23](chapters/23-governing-agent-identity-capabilities-and-human-approval.md) |
| Accept selected external training evidence | [Chapter 26](chapters/26-verifying-contractor-credentials.md) |
| Qualify cloud hosting and runtime performance independently | [Chapter 29](chapters/29-mapping-the-reference-architecture-to-azure.md) and [Chapter 35](chapters/35-measuring-application-and-workflow-performance.md) |

## Corrections

When reporting an error, identify the edition, chapter, figure or listing, and the observed behaviour. Include tool and package versions for an executable example. Use synthetic data when showing a failure. [Companion repository](https://github.com/thomas-tran/modern-dotnet-architecture)
