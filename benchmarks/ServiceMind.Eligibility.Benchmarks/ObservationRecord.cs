using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.Encodings.Web;
using System.Text.Json;
using BenchmarkDotNet.Engines;
using BenchmarkDotNet.Exporters;
using BenchmarkDotNet.Loggers;
using BenchmarkDotNet.Reports;
using Sinew;

namespace ServiceMind.Eligibility.Benchmarks;

/// <summary>
/// Writes one JSON record per run: the raw iteration timings and statistics of every benchmark, the summary table,
/// and what is needed to repeat the run (machine, OS, SDK, runtime, Sinew version and source revision). The record
/// is written even when a benchmark fails, so a refused or broken run keeps its evidence.
/// </summary>
internal static class ObservationRecord
{
    private static readonly JsonSerializerOptions Indented = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    // The files that decide what the benchmark compiles and runs.
    private static readonly string[] Inputs =
    [
        "benchmarks/ServiceMind.Eligibility.Benchmarks", "benchmarks/Directory.Packages.props",
        "src/ServiceMind.Eligibility", "Directory.Build.props", "Directory.Packages.props", "global.json",
    ];

    public static (string[] BenchmarkArgs, string RecordPath) TakeRecordPath(string[] args, string defaultPath)
    {
        var index = Array.IndexOf(args, "--record");
        if (index < 0)
            return (args, defaultPath);
        if (index == args.Length - 1)
            throw new ArgumentException("--record needs a file path.", nameof(args));
        return ([.. args[..index], .. args[(index + 2)..]], args[index + 1]);
    }

    public static bool Write(Summary summary, string path, string[] commandLine)
    {
        var host = summary.HostEnvironmentInfo;
        var benchmarks = summary.Reports.Select(Describe).ToArray();
        var complete = !summary.HasCriticalValidationErrors && benchmarks.Length > 0
            && summary.Reports.All(report => report.Success && report.ResultStatistics is not null);
        var table = new AccumulationLogger();
        MarkdownExporter.Console.ExportToLog(summary, table);

        var record = new
        {
            benchmark = "Chapter 31: CheckEligibility through a bare handler, a manual protected path and Sinew's generated route",
            recordedAtUtc = DateTimeOffset.UtcNow.ToString("O"),
            boundary = "one call of each path; the input, container, scopes and callers are built in setup, outside timing",
            commandLine,
            complete,
            source = new
            {
                revision = Git("rev-parse HEAD"),
                // Null when git is unavailable; empty when every input matches the revision.
                uncommittedInputs = Git($"status --porcelain -- {string.Join(' ', Inputs)}")?
                    .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries),
            },
            sinew = typeof(IDispatcher).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion,
            environment = new
            {
                os = RuntimeInformation.OSDescription,
                architecture = RuntimeInformation.OSArchitecture.ToString(),
                logicalProcessors = Environment.ProcessorCount,
                sdk = host.DotNetSdkVersion.Value,
                runtime = RuntimeInformation.FrameworkDescription,
                benchmarkDotNet = host.BenchmarkDotNetVersion,
                // BenchmarkDotNet's own description: processor model, OS, SDK and the runtime of each job.
                summary = host.ToFormattedString().Concat(summary.AllRuntimes.Split('\n'))
                    .Select(line => line.Trim()).Where(line => line.Length > 0).ToArray(),
            },
            table = table.GetLog().ReplaceLineEndings("\n").Split('\n'),
            benchmarks,
        };
        var destination = Path.GetFullPath(path);
        Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
        File.WriteAllText(destination, JsonSerializer.Serialize(record, Indented) + Environment.NewLine);
        Console.WriteLine($"Observation record: {destination}");
        if (!complete)
            Console.WriteLine("The run is incomplete: at least one benchmark failed, so its row has no result.");
        return complete;
    }

    private static object Describe(BenchmarkReport report)
    {
        var descriptor = report.BenchmarkCase.Descriptor;
        var statistics = report.ResultStatistics;
        return new
        {
            method = descriptor.WorkloadMethod.Name,
            description = descriptor.WorkloadMethodDisplayInfo.Trim('\''),
            category = string.Join(", ", descriptor.Categories),
            baseline = descriptor.Baseline,
            job = report.BenchmarkCase.Job.DisplayInfo,
            succeeded = report.Success && statistics is not null,
            // A statistic that one iteration cannot give (a dry run's spread, for example) is written as null.
            statistics = statistics is null ? null : new
            {
                n = statistics.N,
                meanNs = Finite(statistics.Mean),
                medianNs = Finite(statistics.Median),
                standardDeviationNs = Finite(statistics.StandardDeviation),
                standardErrorNs = Finite(statistics.StandardError),
                // BenchmarkDotNet's Error column: half the 99.9% confidence interval of the mean.
                errorNs = Finite(statistics.ConfidenceInterval.Margin),
                confidenceLevel = statistics.ConfidenceInterval.Level.ToString(),
                minNs = Finite(statistics.Min),
                p95Ns = Finite(statistics.Percentiles.P95),
                maxNs = Finite(statistics.Max),
            },
            allocatedBytesPerOperation = report.GcStats.GetBytesAllocatedPerOperation(report.BenchmarkCase),
            gen0CollectionsPer1000Operations = report.GcStats.TotalOperations == 0
                ? 0
                : report.GcStats.Gen0Collections * 1000.0 / report.GcStats.TotalOperations,
            // The raw timings the statistics come from: every actual workload and overhead iteration.
            measurements = report.AllMeasurements
                .Where(m => m.IterationStage == IterationStage.Actual
                    && m.IterationMode is IterationMode.Workload or IterationMode.Overhead)
                .Select(m => new
                {
                    mode = m.IterationMode.ToString(),
                    launch = m.LaunchIndex,
                    iteration = m.IterationIndex,
                    operations = m.Operations,
                    nanoseconds = m.Nanoseconds,
                })
                .ToArray(),
        };
    }

    private static double? Finite(double value) => double.IsFinite(value) ? value : null;

    private static string? Git(string arguments)
    {
        try
        {
            using var git = Process.Start(new ProcessStartInfo("git", arguments)
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
            });
            if (git is null)
                return null;
            var errors = git.StandardError.ReadToEndAsync();
            var output = git.StandardOutput.ReadToEnd();
            git.WaitForExit();
            errors.Wait();
            return git.ExitCode == 0 ? output.Trim() : null;
        }
        catch (System.ComponentModel.Win32Exception)
        {
            return null;
        }
    }
}
