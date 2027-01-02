namespace NetEvolve.Schemas.Xsd.Tests.Unit.Override;

using System;
using System.Diagnostics;
using System.Linq;
using NetEvolve.Schemas.Xsd.Tests.Unit.Composition;
using static NetEvolve.Schemas.Xsd.Tests.Unit.Composition.CompositionFixture;

/// <summary>Looking up the replaced components of an override takes time linear in the number of components (#1964).</summary>
public class OverrideScalingTests
{
    private const int Small = 2_000;
    private const int Factor = 8;
    private const int Runs = 5;

    // Both measurements load the same number of components: the small input Factor times in a row, the large input once.
    // So they take about equally long and other processes slow both down alike; a single small load would often escape
    // an interruption that hits every large load. With linear loading the large input takes about as long as the small
    // batch, with quadratic loading up to Factor = 8 times as long.
    [Test]
    [NotInParallel]
    public async Task Override_WithManyComponents_LoadsInLinearTime(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var small = TimeSpan.MaxValue;
        var large = TimeSpan.MaxValue;

        // The fastest of several alternating runs drops the runs that JIT, GC or other processes slowed down.
        for (var run = 0; run < Runs; run++)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var elapsed = await MeasureAsync(Small, Factor);
            small = elapsed < small ? elapsed : small;

            elapsed = await MeasureAsync(Small * Factor, 1);
            large = elapsed < large ? elapsed : large;
        }

        await Assert.That(large.TotalMilliseconds / small.TotalMilliseconds).IsLessThan(4);
    }

    private static async Task<TimeSpan> MeasureAsync(int count, int loads)
    {
        var types = string.Concat(
            Enumerable
                .Range(0, count)
                .Select(i => $"<xs:simpleType name=\"t{i}\"><xs:restriction base=\"xs:string\"/></xs:simpleType>")
        );
        var root = Schema($"<xs:override schemaLocation=\"b.xsd\">{types}</xs:override>");
        var resolver = new MapResolver().Add("file:///b.xsd", Schema(types));

        // Garbage of the previous run is not part of this one.
        GC.Collect();
        var watch = Stopwatch.StartNew();
        var result = Load(root, resolver);
        for (var load = 1; load < loads; load++)
        {
            result = Load(root, resolver);
        }

        watch.Stop();

        await Assert.That(result.Issues.Count).IsEqualTo(0);
        await Assert.That(result.Set.Units.Count).IsEqualTo(2);
        return watch.Elapsed;
    }
}
