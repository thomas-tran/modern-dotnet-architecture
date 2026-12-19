# Chapter 32. Source generation, Sinew and Native AOT

The eligibility operation has a known input, caller policy and result. Alex wants to publish it as a small native executable. Daniel's credential lesson uses another set of dependencies, including JSON serialisation that works only after reflection is explicitly re-enabled.

Those are different compositions. Before comparing startup speed, the team must establish which executable can preserve which behaviour.

**Compilation** translates source into executable forms. **Just-in-time compilation**, or **JIT**, produces native machine code during execution. **Ahead-of-time compilation**, or **AOT**, performs that work before execution. **Native AOT** publishes a self-contained native application for a selected operating system and processor target. [Native AOT deployment](https://learn.microsoft.com/en-us/dotnet/core/deploying/native-aot/)

## Separate source generation from native compilation

The source generators from Chapter 8 emit more source during the build. Sinew generates the module registration and a dispatch route for each message, which connects the message to its handler and checks. The eligibility project also uses a generated regular expression and JSON metadata.

These mechanisms have different responsibilities.

| Generated artefact | Application responsibility |
| --- | --- |
| Sinew module and dispatch-route code | Connect typed operations, declared checks and handlers |
| Regular expression implementation | Recognise the bounded catalogue fixture |
| JSON type metadata | Describe input and result types crossing HTTP |

A generated dispatcher can run in a JIT application. Source generation does not automatically make every other dependency compatible with Native AOT. Figure 32.1 follows the generated artefacts into both publications.

```mermaid
flowchart TB
    accTitle: Figure 32.1
    accDescr: The build generates dispatch routes, regular expressions and JSON metadata from known types. It publishes self-contained JIT and Native AOT executables for win-x64. The same HTTP fixtures check status, reason and business answer for both.
    Source[Messages, handlers and payload types] --> Generation[Generate dispatch routes, regex and JSON metadata]
    Generation --> Jit[Self-contained JIT publication for win-x64]
    Generation --> Native[Native AOT publication for win-x64]
    Jit --> Contract[Same HTTP contract runner]
    Native --> Contract
    Contract --> Evidence[Compare status, reason and business answer]
```

*Figure 32.1. Source generation supplies known code paths to either publication model. Behavioural parity belongs to the resulting executable.*

**Reflection** inspects types and members at runtime. **Trimming** removes code the publisher determines is unnecessary. Dynamic type selection can require information the publisher cannot infer. Native AOT also constrains dynamic code generation. Investigate the specific warning and path rather than applying a broad suppression.

## Qualify the small host first

The current project targets .NET 10 and pins Sinew 1.0.0. It uses ASP.NET Core's slim host and explicit JSON metadata for Scenario and Decision.

Use Windows x64, the .NET 10 SDK, PowerShell 7 and the native compiler prerequisites in the lab guide. The SDK alone can build the JIT control; Native AOT also needs the stated native toolchain. Without that toolchain, follow the JIT path and read the verification record in the lab guide linked below. Run from the repository root.

```powershell
dotnet publish src/ServiceMind.Eligibility -c Release -r win-x64 --self-contained -p:PublishAot=false -o artifacts/jit
dotnet publish src/ServiceMind.Eligibility -c Release -r win-x64 --self-contained -p:PublishAot=true -o artifacts/aot
& ./scripts/Test-Eligibility.ps1 -Binary artifacts/jit/ServiceMind.Eligibility.exe,artifacts/aot/ServiceMind.Eligibility.exe
```

The runner starts each executable on a fresh loopback port. It checks the page and ten HTTP scenarios, then compares decision bodies. The recorded Windows x64 runs passed. [Compiler prerequisites and lab record](../../guide/01-onboarding-eligibility.md)

Follow the qualification in order.

1. **Fix the source and target.** Record source revision, SDK, package and runtime identifier.
2. **Publish the JIT control.** It provides the behaviour to compare from the same source. The JIT build can still fall back to reflection-based JSON, so a missing metadata entry passes there and fails in the native build.
3. **Publish the native target.** Investigate diagnostics by dependency and affected path.
4. **Exercise successful answers.** Include eligible, outside-policy and manual-review results.
5. **Exercise failure shapes.** Include invalid input, unknown actor, employee denial and agent denial.
6. **Compare complete results.** Matching HTTP status alone would miss a changed reason or business answer.
7. **Retain the artefacts and scope.** A new platform or dependency needs its own result.

This test establishes the selected public contract. It does not establish startup speed, steady throughput or the compatibility of every unexercised type.

## Trace a failure response through metadata

Publish the host and give it two calls before measuring a single startup. A manager’s seven-day query exercises the ordinary result. An assistant’s request exercises the denied path, which still has to write a JSON body. A native process that starts and returns one eligible answer has exercised only the first of those paths. Inspect how the endpoint supplies Decision metadata on denial, then run the parity checks across both binaries.

```csharp
return result.Failure == FailureKind.Denied
    ? Results.Json(new Decision("denied", result.Problem!.Code), LabJson.Default.Decision, statusCode: 403)
    : Results.StatusCode(500);
```

This is an excerpt from the existing endpoint after dispatch. LabJson.Default supplies generated type information for the denied result. It is not generated dispatch metadata. One describes bytes crossing HTTP, while the other connects a message to a handler.

Suppose a new endpoint returns AdditionalReviewDetail. Add that type to the appropriate JSON context and test its actual response. Merely publishing after the code change may not exercise the path that serialises it. Figure 32.2 traces the check for a new response type.

```mermaid
sequenceDiagram
    accTitle: Figure 32.2
    accDescr: Add a response type and its metadata and publish both control and native builds. The contract runner invokes the new result path and denial paths on each, then reports any mismatched public response with its triggering input.
    participant D as Developer
    participant B as Build
    participant J as JIT executable
    participant A as Native executable
    participant T as Contract runner
    D->>B: Add a response type and metadata
    B->>J: Publish control
    B->>A: Publish native target
    T->>J: Trigger the new result and denial paths
    T->>A: Trigger identical paths
    T->>T: Compare full public results
    T-->>D: Parity or a classified failing input
```

*Figure 32.2. Qualification follows the path that actually returns a type. Compile success alone does not inspect every result shape.*

If the native result fails while the JIT control passes, retain the exact input and inspect binding, generated route and serialiser metadata separately. Changing several registrations at once can hide the cause.

## Learn from the credential composition

Chapter 23 pins SdJwt.Net 1.0.10 and explicitly enables reflection-based JSON serialisation for its file-based JIT lesson. A .NET 10 file-based program targets Native AOT by default, and that default also turns off reflection-based JSON, even under `dotnet run`. Without the `#:property` line, issuance failed for that reason.

The observation identifies a real dependency boundary. The lesson proves its JIT protocol path and negative cases. It does not qualify an AOT credential service. Another configuration, adapter or package version requires its own assessment.

Keep evidence by executable composition.

| Composition | Evidence available | Additional qualification |
| --- | --- | --- |
| Eligibility host | Recorded Windows x64 JIT/AOT HTTP parity | New payloads, target platforms and sustained load |
| Credential console lesson | JIT issue, present and verify, with negative cases | Native serialisation and complete verification-host paths |
| Durable worker | Local JIT web and worker processes on PostgreSQL and RabbitMQ, with recovery checks | Native publish; Sinew 1.0.0's RabbitMQ adapter does not claim Native AOT |
| AI adapter | Structured local-runner exercise and saved fixtures | Selected runtime, model client and host composition |

An application can choose a JIT credential or provider worker and a native eligibility host. That deployment split has operational cost and should be justified by measured benefit or an existing privilege boundary. Native compilation does not determine business ownership.

## Decide whether the runtime change is worthwhile

Native AOT is not the only precompiled option. **ReadyToRun** stores native code inside ordinary assemblies and keeps the JIT for what it could not precompile. It supports reflection and dynamic loading, so it needs no trimming or AOT-compatible dependencies. It improves startup less than Native AOT. This book does not measure it; measure it alongside the JIT and AOT builds before choosing it for a deployment. [ReadyToRun compilation](https://learn.microsoft.com/en-us/dotnet/core/deploying/ready-to-run)

A known type graph and narrow operation make eligibility a useful first AOT boundary. More dependencies add build, compatibility and diagnostic work. Compare that work with the actual startup, size, memory and throughput needs. Size is easy to check. The native executable timed in Chapter 33 is a single 10.8 MB file, not counting its symbol file. The self-contained JIT publication timed beside it is 339 files totalling 111 MB. This book does not measure memory.

A laptop process starting quickly does not establish Azure activation time. A cloud path can include replica scheduling, image retrieval, identity and connection setup. Measure the interval relevant to the deployment decision.

### Exercise a newly introduced dependency

Add a response shape in a separate branch, trigger it in both builds and explain which generated metadata makes it available. Then consider adding credential verification to the same process. List the new dependency paths before changing the runtime claim.

If qualification is costly and no measured requirement needs the composition to be native, retaining JIT is a valid decision. The existing native eligibility executable can still remain useful as its own qualified operation.

## Run, expect, break

**Run.** After the two publish commands in "Qualify the small host first", run the contract runner on both executables from the repository root.

```powershell
& ./scripts/Test-Eligibility.ps1 -Binary artifacts/jit/ServiceMind.Eligibility.exe,artifacts/aot/ServiceMind.Eligibility.exe
```

**Expect.** One line per executable, in the order given.

```text
artifacts/jit/ServiceMind.Eligibility.exe passed 10 HTTP cases and the home page check.
artifacts/aot/ServiceMind.Eligibility.exe passed 10 HTTP cases and the home page check.
```

**Break.** In `scripts/Test-Eligibility.ps1`, change the expected reason on the `agent` row from `'caller-kind-not-allowed'` to `'policy-denied'`, the employee's reason, and run again. The run stops at the JIT build with `Unexpected HTTP contract for agent:` and the actual response, `"Code": 403` with `"reason": "caller-kind-not-allowed"`. Both denials return 403, so a status-only check would have passed this row. The runner catches the change because it compares the reason, which is why step 6 compares complete results. Revert the line, and give the response shape from the exercise above its own row.

Both executable forms now return the same tested answers. Chapter 33, *Measuring application and workflow performance*, uses those artefacts to measure the first correct response and keeps that result separate from completed onboarding.

[Book contents](../CONTENTS.md) · [Previous chapter](31-understanding-the-cost-of-application-architecture.md) · [Next chapter](33-measuring-application-and-workflow-performance.md)
