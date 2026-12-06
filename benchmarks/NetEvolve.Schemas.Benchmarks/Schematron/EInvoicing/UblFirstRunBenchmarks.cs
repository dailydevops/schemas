namespace NetEvolve.Schemas.Benchmarks.Schematron.EInvoicing;

using BenchmarkDotNet.Attributes;
using NetEvolve.Schemas.Resources.FileSystem;
using NetEvolve.Schemas.Schematron;

/// <summary>
/// First-run cost of the CEN EN 16931 UBL rule set: a freshly compiled validator validates one invoice, so the first
/// rent of a pooled context (name interning) is part of the measurement. The steady-state benchmarks do not show it.
/// </summary>
#pragma warning disable CA1515 // BenchmarkDotNet requires public benchmark classes
public class UblFirstRunBenchmarks
#pragma warning restore CA1515
{
    private byte[] _document = [];
    private byte[] _schema = [];
    private string _schemaPath = string.Empty;
    private ISchematronValidator _validator = null!;

    /// <summary>Fetches the archive and reads the rule set and the invoice.</summary>
    [GlobalSetup]
    public void Setup()
    {
        var root = CenArchive.Fetch();
        _schemaPath = Path.Combine(root, "ubl", "schematron", "EN16931-UBL-validation.sch");
        _schema = File.ReadAllBytes(_schemaPath);
        _document = File.ReadAllBytes(Path.Combine(root, "ubl", "examples", "ubl-tc434-example1.xml"));
    }

    /// <summary>Compiles a new validator before each invocation, outside the measured run.</summary>
    [IterationSetup(Target = nameof(FirstValidate))]
    public void BuildValidator() => _validator = Build();

    /// <summary>Validates the first invoice on a fresh validator.</summary>
    /// <returns>The number of issues.</returns>
    [Benchmark]
    public int FirstValidate() => _validator.Validate(_document.AsSpan()).Issues.Count;

    /// <summary>Compiles the rule set and validates the first invoice.</summary>
    /// <returns>The number of issues.</returns>
    [Benchmark]
    public int BuildAndFirstValidate() => Build().Validate(_document.AsSpan()).Issues.Count;

    /// <summary>
    /// Prints the memory that stays reachable per pooled context: the validator after compilation, after one run,
    /// and after <paramref name="contexts"/> concurrent runs have filled the pool. Run with the <c>retained</c> argument.
    /// </summary>
    /// <param name="contexts">The number of concurrent runs, hence pooled contexts.</param>
    public static void PrintRetained(int contexts)
    {
        var benchmark = new UblFirstRunBenchmarks();
        benchmark.Setup();
        var validator = benchmark.Build();
        var built = GC.GetTotalMemory(forceFullCollection: true);
        _ = validator.Validate(benchmark._document.AsSpan());
        var one = GC.GetTotalMemory(forceFullCollection: true);
        using var gate = new Barrier(contexts);
        var threads = Enumerable
            .Range(0, contexts)
            .Select(index => new Thread(() =>
            {
                gate.SignalAndWait();
                for (var i = 0; i < 20; i++)
                {
                    GC.KeepAlive(validator.Validate(benchmark._document.AsSpan()));
                }
            }))
            .ToArray();
        foreach (var thread in threads)
        {
            thread.Start();
        }

        foreach (var thread in threads)
        {
            thread.Join();
        }

        var pooled = GC.GetTotalMemory(forceFullCollection: true);
        GC.KeepAlive(validator);
        Console.WriteLine($"retained built={built} afterOneRun={one} afterPooled({contexts})={pooled}");
        Console.WriteLine(
            $"retained firstContext={one - built} extraPerContext={(pooled - one) / Math.Max(1, contexts - 1)}"
        );
    }

    private ISchematronValidator Build() =>
        SchemaValidator
            .ForSchematron(_schema, new Uri(_schemaPath).AbsoluteUri)
            .WithResolver(new SandboxedFileSystemResourceResolver(Path.GetDirectoryName(_schemaPath)!))
            .Build();
}
