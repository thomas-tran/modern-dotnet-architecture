# Chapter 34. Source generation, Sinew and Native AOT

Alex can publish the eligibility service in two ways. One lets .NET compile parts of the application while it runs. The other produces a native program for a specific operating system and processor before startup. Before comparing their speed, Alex needs to establish that they give the same answers to the same requests.

**Compilation** translates source into executable forms. **Just-in-time compilation**, or JIT, generates native machine code during execution. **Ahead-of-time compilation**, or AOT, does that work before execution. **Native AOT** publishes a self-contained native application for a specific target.

A **source generator** produces additional C# during the build. **Trimming** removes code the build determines is unnecessary. Dynamic discovery and serialisation paths therefore need special attention. This chapter qualifies the small eligibility host already in the repository. It does not extend that compatibility result to the planned broker, model or credential stack.

## Trace the compilation stages in order

A normal C# build produces an intermediate representation used by .NET. In the JIT path, the runtime turns methods from that representation into native instructions during execution. In the Native AOT path, publishing performs ahead-of-time compilation for the selected platform.

**Source generation** happens earlier. A generator examines source declarations and emits additional source for compilation. Sinew uses generated code for its declared routes and registration. JSON source generation supplies metadata for selected payload types. These mechanisms can reduce reliance on discovering types dynamically at runtime.

They are related but distinct. A source-generated dispatcher can run in a JIT application. A Native AOT application can still fail when another dependency relies on unavailable dynamic behaviour. The compatibility claim belongs to the composed executable and exercised paths.

## Explain trimming and reflection

**Reflection** inspects types and members at runtime. Trimming relies on build analysis to identify the code that needs to remain. A runtime operation that selects a type or member dynamically may require information the publisher cannot infer.

Native AOT also constrains dynamic code generation and other runtime features according to the target platform. Investigate publish warnings at the dependency and code path that produced them. Broad suppression can conceal an untested failure rather than establish safety. [Native AOT limitations](https://learn.microsoft.com/en-us/dotnet/core/deploying/native-aot/)

In the current host, explicit JSON metadata makes the known input and result types available to the serialiser. That is why the denied result path matters as much as the favourable manager result. A route can fail only when an otherwise rare response shape is serialised.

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

## Read the serialiser boundary

The host registers LabJson.Default and explicitly supplies Decision metadata in the denied-response branch. Inspect that branch as well as Results.Ok. A manager-only benchmark could miss a native serialisation failure in HTTP 403.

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

## Qualify the failure path as part of the host

Submit the same ticket as the synthetic agent to both published builds. The endpoint supplies the caller, Sinew applies the caller-kind check, and the endpoint maps the dispatch failure into a JSON response. Verify the response body as well as HTTP 403 so a successful denial cannot hide a different reason or a damaged response.

Then submit a blank ticket. This time the request should fail validation before authorised dispatch, because the application has no useful input to evaluate. These cases exercise different paths even though both prevent an eligibility decision.

Record the tested target, host and payload types with your compatibility result. When adding a library or a new response type, repeat the path that uses it. Chapter 35 measures startup only after those paths behave equivalently.

## Qualify a new dependency independently

A source-generated dispatcher does not automatically make every library in the process AOT-compatible. Provider SDKs may use dynamic code or reflection patterns that require additional metadata or lack support on the target.

Add dependencies through a small experiment, investigate warnings and run their normal entry paths. Record the exact package and platform. If the dependency belongs in a JIT worker, the module boundary can preserve the business contract while selecting a different runtime host.

This is a design option to measure, not a promise that every application should split hosts for AOT. The operational cost must be justified by the workload and compatibility evidence.

## Walk a newly introduced response type

1. **Define its contract.** State the HTTP branch and fields the reader should observe.
2. **Find serialiser discovery.** Establish how the host obtains metadata for that exact type.
3. **Add explicit metadata where required.** Keep it connected to the host's actual serialisation configuration.
4. **Publish both forms.** Investigate warnings and keep the source revision fixed.
5. **Trigger the branch through HTTP.** A type that compiles but is never returned has not exercised its serialiser.
6. **Compare the response.** Check body and status across the managed and native outputs.
7. **Record the supported scope.** Include platform, runtime, package and tested branch.

This is the same reasoning applied by the existing parity runner to the current result shape. Extending that runner is appropriate when the public contract changes.

## Separate compatibility evidence from performance evidence

A successful native executable proves it could be built and started under the tested configuration. Matching the HTTP cases supplies stronger behavioural evidence for those paths. Neither gives a measured startup, memory or throughput advantage.

Part VII deliberately puts qualification before measurement. A benchmark is misleading if the faster output skipped an authorisation branch or returned a different result. Conversely, matching outputs does not prove equal internal work or equal resource use.

A narrow eligibility API is a useful AOT demonstration because its responsibilities and type graph are inspectable. It showcases Sinew's generated registration and dispatch alongside explicit serialisation. The onboarding coordinator adds broker, database, provider and identity dependencies. Qualify that larger composition independently.

The design can retain a JIT worker when one dependency requires it. A host split needs an operating benefit sufficient to justify its deployment and identity cost. Native AOT is a tool to evaluate for the chosen workload, rather than a requirement that every module must share one runtime form.

## Exercise and worked reasoning

Add a new synthetic denial reason through the normal policy path and verify both builds return it consistently. Then add a new result shape in an isolated experiment and identify the metadata that makes its serialisation available.

A successful compile with an untested result type is incomplete evidence. The next chapter specifies how to compare runtime behaviour after correctness parity has been established.

[Book contents](../CONTENTS.md) · [Previous chapter](33-understanding-the-cost-of-application-architecture.md) · [Next chapter](35-measuring-application-and-workflow-performance.md)
