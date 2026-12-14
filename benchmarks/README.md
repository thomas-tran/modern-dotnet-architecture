# Eligibility startup observations

Use PowerShell 7 and the published Windows x64 executables from Chapter 34. Run from the repository root:

```powershell
& ./benchmarks/Measure-Startup.ps1 -Jit artifacts/jit/ServiceMind.Eligibility.exe -Aot artifacts/aot/ServiceMind.Eligibility.exe -Pairs 12 -Output artifacts/startup-observations.json
```

The interval starts before creating each fresh process and ends after decoding and checking the first eligible HTTP response. It includes harness work performed during that interval. Build, script loading and shared HTTP-client initialisation occur outside timing. The two builds alternate first position in each pair; all samples remain in the record.

startup-powershell-observations.json contains the PowerShell run used in Chapter 35, including ordered samples, environment, PowerShell version and executable SHA-256 hashes. Repeat on the target platform rather than treating one local result as a universal comparison.

No sustained mixed-load, full onboarding-workflow or cloud performance measurement is recorded here.
