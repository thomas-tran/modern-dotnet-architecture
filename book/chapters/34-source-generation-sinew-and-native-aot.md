# Chapter 34. Source generation, Sinew and Native AOT

**Manuscript draft · Existing Windows x64 lab**

The team wants a small process that can serve eligibility checks after a fresh start. Before comparing its performance, confirm that the exact same operations still work when the app is compiled ahead of time.

## The design

Native AOT compiles the program to native code during publishing. Trimming and restrictions on dynamic code make generated metadata particularly important. ServiceMind's small ASP.NET Core host uses generated Sinew module registration and a JSON serializer context for its request and response types. In one explicit response branch the endpoint passes the generated decision metadata to the JSON result API. This gives the compiler a known type graph. See the [.NET Native AOT overview](https://learn.microsoft.com/en-us/dotnet/core/deploying/native-aot/).

Keep the AOT experiment scoped to the eligibility host already present in the repository. Adding a broker transport or identity provider changes the dependency set and requires a fresh compatibility check. A successful compile alone is insufficient because failing paths can still matter.

## Follow the request

```mermaid
sequenceDiagram
    participant A as Developer
    participant B as Publish pipeline
    participant C as JIT executable
    participant D as AOT executable
    participant E as Contract runner
    A->>B: Publish same source in Release
    B-->>C: Self-contained JIT build
    B-->>D: Native image
    E->>C: Exercise HTTP contract
    E->>D: Exercise identical HTTP contract
    E->>E: Compare bodies and statuses
```

*Figure 34.1. The two publish outputs receive the same contract tests. Response parity is the acceptance criterion.*

## Walk through the steps

1. **Install prerequisites.** Use the .NET 10 SDK, Python 3 and the [Native AOT compiler prerequisites](https://learn.microsoft.com/en-us/dotnet/core/deploying/native-aot/). The verified target is Windows x64.

2. **Publish the regular build.** Run `dotnet publish src/ServiceMind.Eligibility -c Release -r win-x64 --self-contained -p:PublishAot=false -o artifacts/jit`.

3. **Publish the native build.** Run `dotnet publish src/ServiceMind.Eligibility -c Release -r win-x64 --self-contained -p:PublishAot=true -o artifacts/aot`. Investigate trimming or dynamic-code warnings. Avoid blanket suppressions for unexplained warnings.

4. **Run both binaries.** Run `python tests/eligibility.py artifacts/jit/ServiceMind.Eligibility.exe artifacts/aot/ServiceMind.Eligibility.exe`. The runner opens each on an ephemeral loopback port, probes the home page and sends its HTTP cases.

5. **Inspect the generated path.** Read the registrations and JSON type declarations in [Program.cs](../../src/ServiceMind.Eligibility/Program.cs). Explain why the application can identify its command and response types without reflection-based discovery.

### Inspect an error path as well as the success path

The lab uses a generated serializer context for the synthetic scenario and decision types. The HTTP 403 path supplies its generated decision metadata when it constructs the response. Test that branch explicitly. A benchmark that sends only authorised manager requests would miss failures in how an error payload is written. The contract test also checks invalid input and the browser home page so the published executable proves more than its ability to start.

## Exercise and expected evidence

Both Windows x64 variants passed the ten HTTP checks and returned matching decision bodies using SDK 10.0.116. The [verification record](../../guide/01-onboarding-eligibility.md#verification-record) lists the environment. Try the duplicated build on another supported target and record the prerequisites and results separately.

## Trade-offs and limits

Publication tests compatibility for the executable and paths that were exercised. The complete planned ServiceMind stack includes dependencies outside this test. The qualification of those dependencies and the runtime performance comparison remain separate work.

## Carry the decision forward

Chapter 35 uses separate process and load measurements to determine whether this compatible AOT build is worth operating.

[Book contents](../CONTENTS.md) · [Previous · 33. Understanding the cost of application architecture](33-understanding-the-cost-of-application-architecture.md) · [Next · 35. Measuring application and workflow performance](35-measuring-application-and-workflow-performance.md)
