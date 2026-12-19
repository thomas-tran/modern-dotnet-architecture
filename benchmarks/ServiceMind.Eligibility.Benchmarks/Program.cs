using BenchmarkDotNet.Running;
using ServiceMind.Eligibility.Benchmarks;

// Run from the repository root. Every BenchmarkDotNet option is accepted; --record names the observation file.
const string DefaultRecord = "artifacts/eligibility-dispatch-observations.json";
var (benchmarkArgs, recordPath) = ObservationRecord.TakeRecordPath(args, DefaultRecord);
var summary = BenchmarkRunner.Run<EligibilityDispatchBenchmarks>(args: benchmarkArgs);
var complete = ObservationRecord.Write(summary, recordPath, args);
return complete ? 0 : 1;
