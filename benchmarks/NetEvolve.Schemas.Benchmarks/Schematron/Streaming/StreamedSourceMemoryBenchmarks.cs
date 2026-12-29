namespace NetEvolve.Schemas.Benchmarks.Schematron.Streaming;

using BenchmarkDotNet.Attributes;
using NetEvolve.Schemas.Resources;
using NetEvolve.Schemas.Schematron;

/// <summary>
/// A streamed <c>xsl:source-document</c> against the same document read on a tree, for a document of <see cref="Items"/> items that a
/// stream generates while it is read, so the input is never held. The total allocation is linear in the input in both modes, and the streamed
/// run allocates more of it (the garbage of the reader, about 2.8 KB per item, against about 0.3 KB for the tree) and takes about six times as long
/// in this slice; what it gains is a live heap that does not follow the input. That bound cannot be seen in an allocation total, so it is checked by
/// <c>StreamedMemoryTests</c> in the Schematron unit tests, with the same generator.
/// </summary>
#pragma warning disable CA1515 // BenchmarkDotNet requires public benchmark classes
public class StreamedSourceMemoryBenchmarks
#pragma warning restore CA1515
{
    private ISchematronValidator _streamed = null!;
    private ISchematronValidator _tree = null!;

    /// <summary>Gets or sets the number of items of the large document: a size and ten times that size.</summary>
    [Params(10_000, 100_000)]
    public int Items { get; set; }

    /// <summary>Builds both validators and proves that the rule holds, so the whole document is read in both modes.</summary>
    [GlobalSetup]
    public void Setup()
    {
        _streamed = Build(Items, SchematronStreamingMode.Fallback);
        _tree = Build(Items, SchematronStreamingMode.Off);
        if (!Streamed() || !Tree())
        {
            throw new InvalidOperationException("The rule did not hold: the document was not read completely.");
        }
    }

    /// <summary>Validates with the document streamed.</summary>
    /// <returns>Whether the rule holds.</returns>
    [Benchmark]
    public bool Streamed() => _streamed.Validate(StreamingBenchmarkInput.Instance.AsSpan()).IsValid;

    /// <summary>Validates with the document read on a tree.</summary>
    /// <returns>Whether the rule holds.</returns>
    [Benchmark]
    public bool Tree() => _tree.Validate(StreamingBenchmarkInput.Instance.AsSpan()).IsValid;

    private static ISchematronValidator Build(int items, SchematronStreamingMode mode) =>
        SchemaValidator
            .ForSchematron(
                StreamingBenchmarkInput.Schema(items),
                "file:///benchmark/schema.sch",
                new SchematronCompileOptions { Streaming = mode }
            )
            .WithLimits(ValidationLimits.Default.WithMaxResourceSize(2_000_000_000))
            .WithResolver(new GeneratedListResolver(items))
            .Build();

    private sealed class GeneratedListResolver(int items) : IResourceResolver
    {
        public ResourceResult Resolve(in ResourceRequest request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if ((request.ResolvedUri ?? request.Reference) != StreamingBenchmarkInput.DocumentUri)
            {
                return ResourceResult.NotFound("Only the generated list is served.");
            }

            // The result owns the stream and disposes it.
#pragma warning disable CA2000
            return ResourceResult.Found(new GeneratedListStream(items), StreamingBenchmarkInput.DocumentUri);
#pragma warning restore CA2000
        }
    }
}
