using BenchmarkDotNet.Configs;
using BenchmarkDotNet.Diagnosers;
using BenchmarkDotNet.Exporters.Json;
using BenchmarkDotNet.Jobs;
using BenchmarkDotNet.Running;
using BenchmarkDotNet.Toolchains.InProcess.NoEmit;
using NetEvolve.Schemas.Benchmarks.Gate;

// Usage: `gate <report.json> [targetsDirectory] [previousReport.json]` gates a report; `summary <report.json|resultsDirectory> [targetsDirectory]`
// prints a markdown table; anything else runs BenchmarkDotNet.
if (args is ["summary", var results, ..])
{
    return BenchmarkSummary.Run(
        results,
        args.Length > 2 ? args[2] : Path.Combine("benchmarks", "targets"),
        Console.Out
    );
}

if (args is ["limits-probe", var probeKind, var probeAmount])
{
    return NetEvolve.Schemas.Benchmarks.Xsd.Limits.LimitProbe.Run(
        probeKind,
        long.Parse(probeAmount, System.Globalization.CultureInfo.InvariantCulture),
        Console.Out
    );
}

if (args is ["limits-sweep"])
{
    return NetEvolve.Schemas.Benchmarks.Xsd.Limits.LimitProbe.Sweep(Console.Out);
}

if (args is ["retained", ..])
{
    NetEvolve.Schemas.Benchmarks.Schematron.EInvoicing.UblFirstRunBenchmarks.PrintRetained(
        args.Length > 1 ? int.Parse(args[1], System.Globalization.CultureInfo.InvariantCulture) : 8
    );
    return 0;
}

if (args is ["gate", var report, ..])
{
    return BenchmarkGate.Run(
        report,
        args.Length > 2 ? args[2] : Path.Combine("benchmarks", "targets"),
        Console.Out,
        args.Length > 3 ? args[3] : null
    );
}

// The generated benchmark project inherits the repository's warnings-as-errors; its code is not ours to document.
var job = Job.Default.WithArguments([
    new MsBuildArgument("/p:TreatWarningsAsErrors=false"),
    new MsBuildArgument("/p:GenerateDocumentationFile=false"),
]);

// BenchmarkDotNet 0.15.8 does not recognize net11.0 and rejects the out-of-process toolchain there; run in-process on newer runtimes.
if (Environment.Version.Major > 10)
{
    job = job.WithToolchain(InProcessNoEmitToolchain.Instance);
}

// The default 120 s build timeout is too short for the generated project on shared CI runners (it failed the run with zero benchmarks).
var config = ManualConfig
    .Create(DefaultConfig.Instance)
    .WithBuildTimeout(TimeSpan.FromMinutes(10))
    .AddJob(job)
    .AddDiagnoser(MemoryDiagnoser.Default)
    .AddExporter(JsonExporter.Full);
BenchmarkSwitcher.FromAssembly(typeof(Program).Assembly).Run(args, config);
return 0;
