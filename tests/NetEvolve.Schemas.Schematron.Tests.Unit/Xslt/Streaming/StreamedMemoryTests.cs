namespace NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Streaming;

using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Benchmarks.Schematron.Streaming;
using NetEvolve.Schemas.Resources;
using NetEvolve.Schemas.Xml.Limits;

/// <summary>
/// The memory of a streamed <c>xsl:source-document</c> is bounded: the live heap that the run holds while it reads the document does not follow
/// the number of items, whereas the same run on a tree does. The heap is sampled with a full collection from inside the stream, while the
/// document is being read, so the input itself is never held (the stream generates it). The tests run alone, because the heap is shared by the process.
/// </summary>
[NotInParallel]
public class StreamedMemoryTests
{
    private const int Small = 20_000;
    private const int Large = 200_000;
    private const int SampleEvery = 1_000;

    private static long PeakGrowth(int items, SchematronStreamingMode mode)
    {
        var peak = 0L;
        var nextSample = SampleEvery;
        long baseline = 0;
        var resolver = new GeneratedResolver(() =>
        {
            baseline = GC.GetTotalMemory(forceFullCollection: true);
            return new GeneratedListStream(items, produced =>
            {
                if (produced >= nextSample)
                {
                    nextSample = produced + SampleEvery;
                    peak = Math.Max(peak, GC.GetTotalMemory(forceFullCollection: true) - baseline);
                }
            });
        });
        var validator = SchemaValidator
            .ForSchematron(
                StreamingBenchmarkInput.Schema(items),
                "file:///benchmark/schema.sch",
                new SchematronCompileOptions { Streaming = mode }
            )
            .WithLimits(ValidationLimits.Default.WithMaxResourceSize(2_000_000_000))
            .WithResolver(resolver)
            .Build();

        var result = validator.Validate(StreamingBenchmarkInput.Instance.AsSpan());

        // The rule holds only when the sum is the number of items, so the whole document was read.
        return result.IsValid ? peak : throw new InvalidOperationException("The rule did not hold.");
    }

    [Test]
    public async Task Streamed_PeakHeap_StaysBounded_WhenTheInputGrowsTenfold(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var small = PeakGrowth(Small, SchematronStreamingMode.Fallback);
        var large = PeakGrowth(Large, SchematronStreamingMode.Fallback);

        await Assert.That(large).IsLessThan((small * 2) + (64 * 1024));
    }

    [Test]
    public async Task Tree_PeakHeap_GrowsWithTheInput_SoTheMeasurementCanTellTheModesApart(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var small = PeakGrowth(Small, SchematronStreamingMode.Off);
        var large = PeakGrowth(Large, SchematronStreamingMode.Off);

        await Assert.That(large).IsGreaterThan(small * 5);
    }

    [Test]
    public async Task Streamed_PeakHeap_IsFarBelowTheTree_ForTheSameInput(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var streamed = PeakGrowth(Large, SchematronStreamingMode.Fallback);
        var tree = PeakGrowth(Large, SchematronStreamingMode.Off);

        await Assert.That(streamed * 10).IsLessThan(tree);
    }

    private sealed class GeneratedResolver(Func<Stream> open) : IResourceResolver
    {
        public ResourceResult Resolve(in ResourceRequest request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return (request.ResolvedUri ?? request.Reference) == StreamingBenchmarkInput.DocumentUri
                ? ResourceResult.Found(open(), StreamingBenchmarkInput.DocumentUri)
                : ResourceResult.NotFound("Only the generated list is served.");
        }
    }
}
