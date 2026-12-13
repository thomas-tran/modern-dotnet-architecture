# Chapter 34. Source generation, Sinew and Native AOT

**Compilation** translates source into executable forms. **Just-in-time compilation**, or JIT, generates native machine code during execution. **Ahead-of-time compilation**, or AOT, does that work before execution. **Native AOT** publishes a self-contained native application for a specific target.

A **source generator** produces additional C# during the build. **Trimming** removes code the build determines is unnecessary. Dynamic discovery and serialization paths therefore need special attention. This chapter qualifies the small eligibility host already in the repository. It does not extend that compatibility result to the planned broker, model or credential stack.

## Identify the generated responsibilities

The application uses Sinew's generated module registration to connect CheckEligibility to its handler. It uses a generated regular expression for the fixture and a System.Text.Json context for Scenario and Decision.

Those mechanisms solve different problems. Dispatch registration identifies the route. Regex generation implements matching. JSON metadata describes the types crossing the HTTP boundary. A successful native build needs the exercised paths to remain available through all three.

```mermaid
flowchart LR
    Source[Eligibility source] --> Gen[Generators and compiler]
    Gen --> JIT[Self-contained JIT output]
    Gen --> AOT[Native AOT output]
    JIT --> HTTP[Identical HTTP scenarios]
    AOT --> HTTP
    HTTP --> Compare[Compare statuses and bodies]
```

*Figure 34.1. The same source produces two artifacts. The contract runner checks their public behaviour, including denial and invalid-input paths.*

Native AOT has platform-specific prerequisites and restrictions. Use Microsoft's current instructions for the chosen target rather than assuming that installing the managed SDK supplies the native compiler. [Native AOT deployment](https://learn.microsoft.com/en-us/dotnet/core/deploying/native-aot/)

## Read the serializer boundary

The host registers LabJson.Default and explicitly supplies Decision metadata in the denied-response branch. Inspect that branch as well as Results.Ok. A manager-only benchmark could miss a native serialization failure in HTTP 403.

The input binder, returned result and browser page all belong to the exercised feature. Startup alone establishes less than the full contract test.

When adding a new payload type, update the relevant metadata and verify its actual response path. Suppressing a trimming warning without understanding the missing path creates a fragile compatibility claim.

## Publish and run the existing lab

Use Windows x64, the .NET 10 SDK, Python 3 and the Native AOT compiler prerequisites documented in the lab guide. Run from the repository root.

```powershell
dotnet publish src/ServiceMind.Eligibility -c Release -r win-x64 --self-contained -p:PublishAot=false -o artifacts/jit
dotnet publish src/ServiceMind.Eligibility -c Release -r win-x64 --self-contained -p:PublishAot=true -o artifacts/aot
python tests/eligibility.py artifacts/jit/ServiceMind.Eligibility.exe artifacts/aot/ServiceMind.Eligibility.exe
```

The existing verification record reports parity on the tested Windows target. The runner starts each output on an ephemeral loopback port, checks the home page and exercises ten HTTP cases. [Lab and verification record](../../guide/01-onboarding-eligibility.md)

## Walk through the evidence

```mermaid
sequenceDiagram
    participant D as Developer
    participant P as Publish pipeline
    participant R as Contract runner
    participant J as JIT app
    participant A as AOT app
    D->>P: Publish same revision for win-x64
    P-->>J: Self-contained managed application
    P-->>A: Native application
    R->>J: Run supported HTTP cases
    R->>A: Run identical HTTP cases
    R->>R: Compare statuses and decision bodies
```

*Figure 34.2. Parity is measured at the application's entry point. Both artifacts must satisfy the same checks.*

1. **Fix the source revision.** Record SDK, package and target.
2. **Publish both forms.** Treat warnings as findings to investigate.
3. **Run the public contract.** Include agent denial, employee denial, favourable and unfavourable durations, ambiguous text and invalid input.
4. **Compare bodies.** Matching HTTP status alone would miss a changed business reason.
5. **Inspect generated code.** Use Chapter 9's emitted-source walkthrough to connect declarations to registrations and serializers.
6. **Record scope.** Name the target and paths exercised. A new dependency or platform requires new evidence.

## Decide which host benefits

A small eligibility API can be a useful AOT boundary because it has a known type graph and narrow responsibility. The full workflow includes provider SDKs, brokers and identity integrations with additional compatibility requirements.

The modular design allows separate runtime qualification without changing who owns business policy. A JIT worker and an AOT query host can collaborate through the same application contracts if the composition and deployment are deliberately designed.

Whether that split is worthwhile depends on measured startup, memory, throughput, build effort and operating costs. Native compilation can change those dimensions differently. Do not infer a cloud cold-start result solely from a laptop executable starting successfully.

## Inspect a known error path

The explicit 403 branch in Program.cs supplies the generated Decision metadata to the JSON result. That makes it a useful example of a path a success-only test would miss.

Follow the request as an agent. The caller-kind check denies it, the endpoint maps the dispatch problem and the serializer writes the body. The Native AOT executable must exercise that exact branch to support its denial-parity claim.

Now follow invalid input. Binding and endpoint validation have different responsibilities. Tests should describe which malformed cases belong to the public contract and which framework-generated responses remain outside the sample's current custom mapping.

## Qualify a new dependency independently

A source-generated dispatcher does not automatically make every library in the process AOT-compatible. Provider SDKs may use dynamic code or reflection patterns that require additional metadata or lack support on the target.

Add dependencies through a small experiment, investigate warnings and run their normal entry paths. Record the exact package and platform. If the dependency belongs in a JIT worker, the module boundary can preserve the business contract while selecting a different runtime host.

This is a design option to measure, not a promise that every application should split hosts for AOT. The operational cost must be justified by the workload and compatibility evidence.

## Exercise and worked reasoning

Add a new synthetic denial reason through the normal policy path and verify both builds return it consistently. Then add a new result shape in an isolated experiment and identify the metadata that makes its serialization available.

A successful compile with an untested result type is incomplete evidence. The next chapter specifies how to compare runtime behaviour after correctness parity has been established.

[Book contents](../CONTENTS.md) · [Previous chapter](33-understanding-the-cost-of-application-architecture.md) · [Next chapter](35-measuring-application-and-workflow-performance.md)
