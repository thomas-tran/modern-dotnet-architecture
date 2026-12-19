# Eligibility benchmarks

Two harnesses live here. Both write a JSON record that keeps every observation together with the machine, the toolchain and the source revision.

## Dispatch cost (Chapter 31)

`ServiceMind.Eligibility.Benchmarks` times one `CheckEligibility` call three ways: the bare handler, a hand-written protected path and the route Sinew generates. It compiles the eligibility host's own access policy, handler and callers, so both protected paths apply the `Requests.Review` policy for user callers. They are timed for an allowed caller (the manager) and a denied one (an employee).

Before timing, setup checks that both protected paths return the bare handler's answer for the manager, `policy-denied` for the employee and `caller-kind-not-allowed` for the agent. If either path answers differently, setup throws, no row is timed and the process exits with 1.

Use the .NET 10 SDK on a quiet machine. Run from the repository root:

```powershell
dotnet run -c Release --project benchmarks/ServiceMind.Eligibility.Benchmarks -- --record benchmarks/eligibility-dispatch-sinew-1.0.0-observations.json
```

Every BenchmarkDotNet option is accepted after `--`. Without `--record`, the record goes to `artifacts/eligibility-dispatch-observations.json`. The record holds BenchmarkDotNet's table and summary, each benchmark's statistics, allocations and individual measurements, the operating system, processor, SDK, runtime, Sinew and BenchmarkDotNet versions, the source revision and any uncommitted change to the inputs. `complete` is false when a benchmark failed.

## First correct response (Chapter 33)

Use PowerShell 7 and the published Windows x64 executables from Chapter 32. Run from the repository root:

```powershell
& ./benchmarks/Measure-Startup.ps1 -Jit artifacts/jit/ServiceMind.Eligibility.exe -Aot artifacts/aot/ServiceMind.Eligibility.exe -Pairs 12 -Output artifacts/startup-observations.json
```

The interval starts before creating each fresh process and ends after decoding and checking the first eligible HTTP response. It includes harness work performed during that interval. Build, script loading and shared HTTP-client initialisation occur outside timing. The two builds reverse their order in each new pair; all samples remain in the record.

The script records the SDK, the source revision, any uncommitted change to its inputs, and the runtime and Sinew versions listed beside each JIT executable. A Native AOT executable has no dependency manifest, so those two fields are empty for it. If a sample fails, the script still writes the record, marked incomplete, with every earlier sample and the failure, then stops with the error.

The [Sinew 1.0.0 startup record](startup-sinew-1.0.0-observations.json) contains the PowerShell run used in Chapter 33, including ordered samples, environment, PowerShell version and executable SHA-256 hashes. It was written before the harness recorded the SDK, runtime, Sinew version and source revision. The self-contained JIT build with the recorded hash lists runtime 10.0.16 and Sinew 1.0.0 in its dependency manifest; the SDK and the source revision were not kept. The [earlier release-candidate record](startup-powershell-observations.json) remains available for provenance. Repeat on the target platform before drawing a broader conclusion.

No sustained mixed-load, full onboarding-workflow or cloud performance measurement is recorded here.
